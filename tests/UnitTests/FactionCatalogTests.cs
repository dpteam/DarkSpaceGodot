using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога фракций, ниш, рангов, отношений, событий и сидов.</summary>
public sealed class FactionCatalogTests
{
    [Fact]
    public void Catalog_ContainsSixLoreFactions_WithNichesRanksCampaignsAndBehavior()
    {
        Assert.Equal(6, FactionCatalog.Count);
        Assert.Equal(6, FactionCatalog.All.Count);
        Assert.Equal(6, FactionCatalog.FactionCount);

        var names = new List<string>();
        FactionBehaviorFlags allBehavior = FactionBehaviorFlags.None;
        int schismProne = 0;
        for (int i = 0; i < FactionCatalog.All.Count; i++)
        {
            FactionDefinition definition = FactionCatalog.All[i];
            Assert.Equal((FactionId)i, definition.Id);
            Assert.Equal(definition, FactionCatalog.GetById(definition.Id));
            Assert.True(FactionCatalog.IsKnownFaction(definition.Id));
            Assert.False(string.IsNullOrWhiteSpace(definition.Name));
            Assert.False(string.IsNullOrWhiteSpace(definition.Ideology));
            AssertValidColor(definition.PrimaryColorHex);
            AssertValidColor(definition.SecondaryColorHex);
            Assert.NotEqual(FactionBehaviorFlags.None, definition.Behavior);
            Assert.InRange(definition.StartingReputation, FactionState.MinReputation, FactionState.MaxReputation);
            Assert.InRange(definition.BaseTariffPermille, 0, 1000);
            if (definition.SchismProne)
            {
                schismProne++;
            }

            Assert.True(definition.LeaderCandidates.Count >= 3);
            var candidateNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string candidate in definition.LeaderCandidates)
            {
                Assert.False(string.IsNullOrWhiteSpace(candidate));
                Assert.True(candidateNames.Add(candidate));
            }

            Assert.Equal(FactionCatalog.RankCount, definition.RankTitles.Count);
            var rankTitles = new HashSet<string>(StringComparer.Ordinal);
            foreach (string title in definition.RankTitles)
            {
                Assert.False(string.IsNullOrWhiteSpace(title));
                Assert.True(rankTitles.Add(title));
            }

            Assert.NotEmpty(definition.FavoriteCommodities);
            foreach (int commodityId in definition.FavoriteCommodities)
            {
                AssertCommodityId(commodityId);
                Assert.True(definition.IsFavorite(commodityId));
                Assert.False(definition.IsForbidden(commodityId));
            }

            foreach (int commodityId in definition.ForbiddenCommodities)
            {
                AssertCommodityId(commodityId);
                Assert.True(definition.IsForbidden(commodityId));
                Assert.False(definition.IsFavorite(commodityId));
            }

            Assert.NotEmpty(definition.Campaigns);
            var campaignIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (FactionCampaignDef campaign in definition.Campaigns)
            {
                Assert.False(string.IsNullOrWhiteSpace(campaign.Id));
                Assert.True(campaignIds.Add(campaign.Id));
                Assert.False(string.IsNullOrWhiteSpace(campaign.Name));
                Assert.False(string.IsNullOrWhiteSpace(campaign.Goal));
                Assert.InRange(campaign.DurationSeconds, 1, 86400);
                Assert.InRange(campaign.RewardReputation, 1, 100);
                Assert.NotEmpty(campaign.TargetCommodities);
                foreach (int commodityId in campaign.TargetCommodities)
                {
                    AssertCommodityId(commodityId);
                }
            }

            names.Add(definition.Name);
            allBehavior |= definition.Behavior;
        }

        Assert.Equal(2, schismProne);
        Assert.True(FactionCatalog.GetById(FactionId.OrderOfKeepers).SchismProne);
        Assert.True(FactionCatalog.GetById(FactionId.GreatArchitectCult).SchismProne);
        Assert.Contains(names, name => name.Contains("Орден", StringComparison.Ordinal));
        Assert.Contains(names, name => name.Contains("Синдикат", StringComparison.Ordinal));
        Assert.Contains(names, name => name.Contains("Империя", StringComparison.Ordinal));
        Assert.Contains(names, name => name.Contains("Приход", StringComparison.Ordinal));
        Assert.Contains(names, name => name.Contains("Гильдия", StringComparison.Ordinal));
        Assert.Contains(names, name => name.Contains("Ржавые", StringComparison.Ordinal));
        Assert.True((allBehavior & FactionBehaviorFlags.Trade) != 0);
        Assert.True((allBehavior & FactionBehaviorFlags.Patrol) != 0);
        Assert.True((allBehavior & FactionBehaviorFlags.Piracy) != 0);
        Assert.True((allBehavior & FactionBehaviorFlags.Missions) != 0);
        Assert.True((allBehavior & FactionBehaviorFlags.Pilgrimage) != 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => FactionCatalog.GetById((FactionId)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => FactionCatalog.GetById((FactionId)(-1)));
        Assert.Null(FactionCatalog.FindById((FactionId)6));
        Assert.False(FactionCatalog.IsKnownFaction((FactionId)6));
        Assert.False(FactionCatalog.IsKnownFaction((FactionId)(-1)));
    }

    [Fact]
    public void Catalog_RelationBaseline_IsSymmetricAndStancesCoverThresholds()
    {
        for (int a = 0; a < FactionCatalog.FactionCount; a++)
        {
            for (int b = 0; b < FactionCatalog.FactionCount; b++)
            {
                int value = FactionCatalog.GetRelationBaseline((FactionId)a, (FactionId)b);
                Assert.InRange(value, FactionState.MinRelation, FactionState.MaxRelation);
                Assert.Equal(value, FactionCatalog.GetRelationBaseline((FactionId)b, (FactionId)a));
                if (a == b)
                {
                    Assert.Equal(0, value);
                }
            }
        }

        int orderSyndicate = FactionCatalog.GetRelationBaseline(FactionId.OrderOfKeepers, FactionId.VoidSyndicate);
        int orderCult = FactionCatalog.GetRelationBaseline(FactionId.OrderOfKeepers, FactionId.GreatArchitectCult);
        int orderEmpire = FactionCatalog.GetRelationBaseline(FactionId.OrderOfKeepers, FactionId.EmpireOfDawn);
        int guildRust = FactionCatalog.GetRelationBaseline(FactionId.FreeTradersGuild, FactionId.RustRaiders);
        int syndicateGuild = FactionCatalog.GetRelationBaseline(FactionId.VoidSyndicate, FactionId.FreeTradersGuild);
        Assert.Equal(FactionRelationStance.Hostile, FactionCatalog.GetStance(orderSyndicate));
        Assert.Equal(FactionRelationStance.Allied, FactionCatalog.GetStance(orderCult));
        Assert.Equal(FactionRelationStance.Neutral, FactionCatalog.GetStance(orderEmpire));
        Assert.Equal(FactionRelationStance.Hostile, FactionCatalog.GetStance(guildRust));
        Assert.Equal(FactionRelationStance.Neutral, FactionCatalog.GetStance(syndicateGuild));

        Assert.Equal(FactionRelationStance.Allied, FactionCatalog.GetStance(FactionCatalog.AllianceThreshold));
        Assert.Equal(FactionRelationStance.Neutral, FactionCatalog.GetStance(FactionCatalog.AllianceThreshold - 1));
        Assert.Equal(FactionRelationStance.Hostile, FactionCatalog.GetStance(FactionCatalog.HostilityThreshold));
        Assert.Equal(FactionRelationStance.Neutral, FactionCatalog.GetStance(FactionCatalog.HostilityThreshold + 1));

        int[] copy = FactionCatalog.GetRelationBaselineArray();
        copy[1] = 9999;
        Assert.Equal(orderSyndicate, FactionCatalog.GetRelationBaseline(FactionId.OrderOfKeepers, FactionId.VoidSyndicate));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FactionCatalog.GetRelationBaseline(FactionId.OrderOfKeepers, (FactionId)42));
    }

    [Fact]
    public void Catalog_RanksAndTitles_ClampReputationAndMatchTierBounds()
    {
        (int Reputation, ReputationTier Tier)[] cases =
        {
            (-5000, ReputationTier.Hated),
            (-1000, ReputationTier.Hated),
            (-601, ReputationTier.Hated),
            (-600, ReputationTier.Hated),
            (-599, ReputationTier.Hostile),
            (-200, ReputationTier.Hostile),
            (-199, ReputationTier.Unfriendly),
            (-1, ReputationTier.Unfriendly),
            (0, ReputationTier.Neutral),
            (199, ReputationTier.Neutral),
            (200, ReputationTier.Friendly),
            (599, ReputationTier.Friendly),
            (600, ReputationTier.Honored),
            (1000, ReputationTier.Honored),
            (5000, ReputationTier.Honored),
        };

        foreach (FactionId faction in Enum.GetValues<FactionId>())
        {
            FactionDefinition definition = FactionCatalog.GetById(faction);
            foreach ((int reputation, ReputationTier expectedTier) in cases)
            {
                FactionRankInfo rank = FactionCatalog.GetRank(faction, reputation);
                Assert.Equal(faction, rank.Faction);
                Assert.Equal(expectedTier, rank.Tier);
                Assert.Equal((int)expectedTier, rank.Order);
                Assert.Equal(definition.RankTitles[(int)expectedTier], rank.Title);
                Assert.Equal(FactionCatalog.GetTierMin(expectedTier), rank.MinReputation);
                Assert.Equal(FactionCatalog.GetTierMax(expectedTier), rank.MaxReputation);
                Assert.InRange(rank.MinReputation, FactionState.MinReputation, FactionState.MaxReputation);
                Assert.InRange(rank.MaxReputation, FactionState.MinReputation, FactionState.MaxReputation);
                Assert.True(rank.MinReputation <= rank.MaxReputation);
            }

            Assert.Equal(
                FactionCatalog.GetRank(faction, -5000).Title,
                FactionCatalog.GetRank(faction, -1000).Title);
            Assert.Equal(
                FactionCatalog.GetRank(faction, 5000).Title,
                FactionCatalog.GetRank(faction, 1000).Title);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => FactionCatalog.GetTierMin((ReputationTier)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => FactionCatalog.GetTierMax((ReputationTier)(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FactionCatalog.GetRank((FactionId)99, 0));
    }

    [Fact]
    public void Catalog_EventDefinitions_AreValidForAllSevenEventTypes()
    {
        Assert.Equal(7, FactionCatalog.EventDefinitions.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int t = 0; t < FactionCatalog.EventDefinitions.Count; t++)
        {
            FactionEventDefinition definition = FactionCatalog.EventDefinitions[t];
            Assert.Equal((FactionEventType)t, definition.Type);
            Assert.Equal(definition, FactionCatalog.GetEventDefinition(definition.Type));
            Assert.True(FactionCatalog.IsKnownEventType(definition.Type));
            Assert.True(definition.Weight > 0);
            Assert.True(definition.CooldownSeconds > 0);
            Assert.True(definition.ChoiceWindowSeconds > 0);
            Assert.Contains("{0}", definition.TitleTemplate, StringComparison.Ordinal);
            Assert.Contains("{0}", definition.TelegraphTemplate, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(definition.TitleTemplate));
            Assert.False(string.IsNullOrWhiteSpace(definition.TelegraphTemplate));

            if (definition.Type == FactionEventType.Election)
            {
                Assert.Empty(definition.Choices);
                Assert.Equal(0, definition.DefaultChoiceIndex);
                continue;
            }

            Assert.InRange(definition.Choices.Count, 2, 3);
            Assert.InRange(definition.DefaultChoiceIndex, 0, definition.Choices.Count - 1);
            foreach (FactionEventChoiceDef choice in definition.Choices)
            {
                Assert.False(string.IsNullOrWhiteSpace(choice.Id));
                Assert.True(ids.Add(definition.Type + ":" + choice.Id));
                Assert.False(string.IsNullOrWhiteSpace(choice.Text));
                Assert.False(string.IsNullOrWhiteSpace(choice.SummaryText));
                Assert.InRange(choice.EffectDurationSeconds, 1, 3600);
                Assert.InRange(choice.EffectCommodityId, -1, CommodityCatalog.Count - 1);
                Assert.Equal(-1, choice.LeaderCandidateIndex);
                Assert.InRange(choice.PriceBiasPermille, 0, 1000);
                Assert.InRange(choice.TariffPermille, 0, 1000);
                Assert.InRange(choice.MissionRewardBiasPermille, 0, 1000);
            }
        }

        Assert.Contains(FactionCatalog.EventDefinitions, d => d.Type == FactionEventType.Strike);
        Assert.Contains(FactionCatalog.EventDefinitions, d => d.Type == FactionEventType.Election);
        Assert.Contains(FactionCatalog.EventDefinitions, d => d.Type == FactionEventType.Schism);
        Assert.Contains(FactionCatalog.EventDefinitions, d => d.Type == FactionEventType.PirateRaid);
        Assert.Contains(FactionCatalog.EventDefinitions, d => d.Type == FactionEventType.Blockade);
        Assert.Contains(FactionCatalog.EventDefinitions, d => d.Type == FactionEventType.Tariff);
        Assert.Contains(FactionCatalog.EventDefinitions, d => d.Type == FactionEventType.GoldRush);
        Assert.Equal(new[] { 12, 13, 14, 15 }, FactionCatalog.GoldRushCommodityIds);

        Assert.Throws<ArgumentOutOfRangeException>(() => FactionCatalog.GetEventDefinition((FactionEventType)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => FactionCatalog.GetEventDefinition((FactionEventType)(-1)));
        Assert.Null(FactionCatalog.FindEventDefinition((FactionEventType)7));
    }

    [Fact]
    public void Seeds_AreDeterministicAndIndependentByPurposeKeyEpochAndVersions()
    {
        ulong root = FactionSeeds.Root(123456UL);
        Assert.Equal(FactionSeeds.Root(123456UL, FactionSeeds.ContentVersion, FactionSeeds.RulesetVersion), root);
        Assert.Equal(root, FactionSeeds.Root(123456UL));
        Assert.NotEqual(root, FactionSeeds.Root(123457UL));
        Assert.NotEqual(root, FactionSeeds.Root(123456UL, 2, 1));
        Assert.NotEqual(root, FactionSeeds.Root(123456UL, 1, 2));
        Assert.Equal(FactionSeeds.Root(123456UL, 0, -5), FactionSeeds.Root(123456UL, 1, 1));

        ulong key = FactionSeeds.PackSystem(4, 17);
        ulong baseline = FactionSeeds.For(root, FactionSeedPurpose.Chance, key, 60, 0);
        Assert.Equal(baseline, FactionSeeds.For(root, FactionSeedPurpose.Chance, key, 60, 0));
        Assert.NotEqual(baseline, FactionSeeds.For(root, FactionSeedPurpose.TypePick, key, 60, 0));
        Assert.NotEqual(baseline, FactionSeeds.For(root, FactionSeedPurpose.Chance, key + 1, 60, 0));
        Assert.NotEqual(baseline, FactionSeeds.For(root, FactionSeedPurpose.Chance, key, 61, 0));
        Assert.NotEqual(baseline, FactionSeeds.For(root, FactionSeedPurpose.Chance, key, 60, 1));
        Assert.Equal(FactionSeeds.Mix(777UL), FactionSeeds.Mix(777UL));
        Assert.NotEqual(FactionSeeds.Mix(1UL), FactionSeeds.Mix(2UL));
        Assert.InRange(FactionSeeds.Permille(baseline), 0, 999);
        Assert.InRange(FactionSeeds.Range(baseline, 3, 9), 3, 8);
        Assert.Equal(3, FactionSeeds.Range(0UL, 3, 9));

        var systemKey = new FactionSystemKey(4, 17);
        Assert.Equal(key, systemKey.Pack());
        Assert.Equal(systemKey, FactionSystemKey.FromPack(key));
        Assert.True(systemKey.IsValid);
        Assert.False(new FactionSystemKey(-1, 0).IsValid);
        Assert.False(new FactionSystemKey(0, -1).IsValid);
        Assert.Equal("G4:S17", systemKey.ToString());
    }

    private static void AssertCommodityId(int id)
    {
        Assert.InRange(id, 0, CommodityCatalog.Count - 1);
        Commodity commodity = CommodityCatalog.GetById(id);
        Assert.Equal(id, commodity.Id);
    }

    private static void AssertValidColor(string color)
    {
        Assert.Equal(7, color.Length);
        Assert.Equal('#', color[0]);
        for (int i = 1; i < color.Length; i++)
        {
            char c = color[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
            Assert.True(hex, $"Недопустимый hex-символ цвета: {color}");
        }
    }
}
