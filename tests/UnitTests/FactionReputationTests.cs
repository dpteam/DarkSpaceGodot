using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты репутации, рангов, отношений и товарных модификаторов фракций.</summary>
public sealed class FactionReputationTests
{
    [Fact]
    public void CreateState_InitializesCatalogDefaults_AndDeterministicLeaders()
    {
        var config = new FactionConfig
        {
            ContentVersion = 1,
            RulesetVersion = 1,
            EventCheckIntervalSeconds = 60,
        };
        FactionState state = FactionSystem.CreateState(FactionTestKit.DefaultSeed, config, startSecond: 120);
        Assert.Equal(FactionTestKit.DefaultSeed, state.WorldSeed);
        Assert.Equal(120, state.CurrentSecond);
        Assert.Equal(120, state.WindowStartSecond);
        Assert.Equal(180, state.NextCheckSecond);
        Assert.Equal(0, state.EventSequence);
        Assert.Equal(0, state.EventsInWindow);
        Assert.Empty(state.ActiveEvents);
        Assert.Empty(state.ActiveEffects);
        Assert.Empty(state.RecentOutcomes);
        Assert.Equal(1, state.Config.ContentVersion);
        Assert.Equal(1, state.Config.RulesetVersion);

        FactionSystem system = FactionSystem.FromState(state);
        Assert.Same(state, system.State);
        Assert.Equal(new[] { "player" }, state.GetActorIds());

        foreach (FactionDefinition definition in FactionCatalog.All)
        {
            Assert.Equal(definition.StartingReputation, system.GetReputation(definition.Id));
            Assert.Equal(definition.StartingReputation, system.GetReputation(definition.Id, "player"));
            Assert.Equal(definition.StartingReputation, system.GetReputation(definition.Id, null));
            int leaderIndex = system.GetLeaderIndex(definition.Id);
            Assert.InRange(leaderIndex, 0, definition.LeaderCandidates.Count - 1);
            Assert.Equal(definition.LeaderCandidates[leaderIndex], system.GetLeaderName(definition.Id));
            Assert.Equal(0, state.GetLastLeaderChangeSecond(definition.Id));
            FactionId other = definition.Id == FactionId.RustRaiders
                ? FactionId.FreeTradersGuild
                : FactionId.RustRaiders;
            Assert.Equal(
                FactionCatalog.GetRelationBaseline(definition.Id, other),
                system.GetRelation(definition.Id, other));
            Assert.Equal(FactionState.MaxRelation, system.GetRelation(definition.Id, definition.Id));
        }

        FactionState secondState = FactionSystem.CreateState(
            FactionTestKit.DefaultSeed,
            config,
            startSecond: 120);
        FactionSystem secondSystem = FactionSystem.FromState(secondState);
        foreach (FactionId faction in Enum.GetValues<FactionId>())
        {
            Assert.Equal(system.GetLeaderName(faction), secondSystem.GetLeaderName(faction));
            Assert.Equal(FactionSystem.FromState(state).GetRelationStance(faction, FactionId.OrderOfKeepers),
                secondSystem.GetRelationStance(faction, FactionId.OrderOfKeepers));
        }

        bool differentLeader = false;
        for (ulong seed = 1; seed <= 32 && !differentLeader; seed++)
        {
            FactionSystem other = FactionSystem.Create(seed);
            if (other.GetLeaderName(FactionId.OrderOfKeepers) != system.GetLeaderName(FactionId.OrderOfKeepers))
            {
                differentLeader = true;
            }
        }

        Assert.True(differentLeader, "Начальный лидер должен зависеть от мирового сида.");

        Assert.Throws<ArgumentOutOfRangeException>(() => FactionSystem.CreateState(1UL, config, startSecond: -1));
        Assert.Throws<ArgumentNullException>(() => FactionSystem.FromState(null!));
    }

    [Fact]
    public void Config_Normalize_ClampsInvalidValues()
    {
        FactionConfig normalized = new FactionConfig
        {
            ContentVersion = 0,
            RulesetVersion = -3,
            EventCheckIntervalSeconds = 0,
            EventChancePermille = 5000,
            MaxActiveEvents = 99,
            MaxEventsPerWindow = -5,
            BudgetWindowSeconds = 0,
            MaxEventChecksPerAdvance = 0,
        }.Normalize();

        Assert.Equal(1, normalized.ContentVersion);
        Assert.Equal(1, normalized.RulesetVersion);
        Assert.Equal(1, normalized.EventCheckIntervalSeconds);
        Assert.Equal(1000, normalized.EventChancePermille);
        Assert.Equal(FactionConfig.MaxActiveEventsLimit, normalized.MaxActiveEvents);
        Assert.Equal(0, normalized.MaxEventsPerWindow);
        Assert.Equal(1, normalized.BudgetWindowSeconds);
        Assert.Equal(1, normalized.MaxEventChecksPerAdvance);
    }

    [Fact]
    public void ApplyReputation_ClampsAndSeparatesActors()
    {
        FactionSystem system = FactionSystem.Create(FactionTestKit.DefaultSeed);
        Assert.Equal(0, system.GetReputation(FactionId.OrderOfKeepers));
        Assert.Equal(-100, system.GetReputation(FactionId.VoidSyndicate));
        Assert.Equal(50, system.GetReputation(FactionId.EmpireOfDawn));
        Assert.Equal(120, system.GetReputation(FactionId.FreeTradersGuild));
        Assert.Equal(-400, system.GetReputation(FactionId.RustRaiders));

        Assert.Equal(150, system.ApplyReputation(FactionId.OrderOfKeepers, 150));
        Assert.Equal(150, system.GetReputation(FactionId.OrderOfKeepers));
        Assert.Equal(1000, system.ApplyReputation(FactionId.OrderOfKeepers, int.MaxValue));
        Assert.Equal(1000, system.GetReputation(FactionId.OrderOfKeepers));
        Assert.Equal(-1000, system.ApplyReputation(FactionId.VoidSyndicate, int.MinValue));
        Assert.Equal(-1000, system.GetReputation(FactionId.VoidSyndicate));

        FactionSystem boundary = FactionSystem.Create(FactionTestKit.DefaultSeed);
        Assert.Equal(700, boundary.ApplyReputation(FactionId.OrderOfKeepers, 700));
        Assert.Equal(500, boundary.ApplyReputation(FactionId.OrderOfKeepers, -200));

        FactionSystem actors = FactionSystem.Create(FactionTestKit.DefaultSeed);
        Assert.Equal(70, actors.ApplyReputation(FactionId.EmpireOfDawn, 20, "clan:dawn"));
        Assert.Equal(50, actors.GetReputation(FactionId.EmpireOfDawn));
        Assert.Equal(70, actors.GetReputation(FactionId.EmpireOfDawn, "clan:dawn"));
        Assert.Equal(10, actors.ApplyReputation(FactionId.OrderOfKeepers, 10, "clan:dawn"));
        Assert.Equal(0, actors.GetReputation(FactionId.OrderOfKeepers));
        Assert.Equal(70, actors.ApplyReputation(FactionId.EmpireOfDawn, 20, "clan:razor"));
        Assert.Equal(new[] { "clan:dawn", "clan:razor", "player" }, actors.State.GetActorIds());

        FactionSystem lazy = FactionSystem.Create(FactionTestKit.DefaultSeed);
        Assert.Equal(50, lazy.GetReputation(FactionId.EmpireOfDawn, "clan:ghost"));
        Assert.Single(lazy.State.GetActorIds());
        Assert.Equal(10, lazy.ApplyReputation(FactionId.OrderOfKeepers, 10, null));
        Assert.Equal(20, lazy.ApplyReputation(FactionId.OrderOfKeepers, 10, "   "));
        Assert.Equal(20, lazy.GetReputation(FactionId.OrderOfKeepers, "player"));

        Assert.Throws<ArgumentOutOfRangeException>(() => lazy.ApplyReputation((FactionId)99, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => lazy.GetReputation((FactionId)(-1)));
        Assert.Throws<ArgumentException>(
            () => lazy.ApplyReputation(FactionId.OrderOfKeepers, 1, new string('a', FactionState.MaxActorIdLength + 1)));
    }

    [Fact]
    public void GetRank_InstanceMatchesCatalogAndTracksActor()
    {
        FactionSystem system = FactionSystem.Create(FactionTestKit.DefaultSeed);
        Assert.Equal(-650, system.ApplyReputation(FactionId.OrderOfKeepers, -650));
        FactionRankInfo hated = system.GetRank(FactionId.OrderOfKeepers);
        Assert.Equal(ReputationTier.Hated, hated.Tier);
        Assert.Equal("Проклятый еретик", hated.Title);
        Assert.Equal(FactionCatalog.GetRank(FactionId.OrderOfKeepers, -650).Title, hated.Title);

        Assert.Equal(650, system.ApplyReputation(FactionId.OrderOfKeepers, 1300));
        FactionRankInfo honored = system.GetRank(FactionId.OrderOfKeepers);
        Assert.Equal(ReputationTier.Honored, honored.Tier);
        Assert.Equal("Хранитель Печати", honored.Title);
        Assert.Equal(600, honored.MinReputation);
        Assert.Equal(1000, honored.MaxReputation);
        Assert.Equal(honored.Title, system.GetRank(FactionId.OrderOfKeepers, 650).Title);

        FactionRankInfo clanRank = system.GetRank(FactionId.OrderOfKeepers, "clan:neutral");
        Assert.Equal(ReputationTier.Neutral, clanRank.Tier);
        Assert.Equal("Мирянин", clanRank.Title);

        system.ApplyReputation(FactionId.OrderOfKeepers, -100, "clan:neutral");
        Assert.Equal(ReputationTier.Unfriendly, system.GetRank(FactionId.OrderOfKeepers, "clan:neutral").Tier);
        Assert.Equal(ReputationTier.Honored, system.GetRank(FactionId.OrderOfKeepers).Tier);
    }

    [Fact]
    public void Relations_AreSymmetricClampedAndValidated()
    {
        FactionSystem system = FactionSystem.Create(FactionTestKit.DefaultSeed);
        int baseline = system.GetRelation(FactionId.OrderOfKeepers, FactionId.VoidSyndicate);
        Assert.Equal(-450, baseline);
        Assert.Equal(FactionRelationStance.Hostile,
            system.GetRelationStance(FactionId.OrderOfKeepers, FactionId.VoidSyndicate));

        Assert.Equal(-350, system.ApplyRelationChange(FactionId.OrderOfKeepers, FactionId.VoidSyndicate, 100));
        Assert.Equal(-350, system.GetRelation(FactionId.VoidSyndicate, FactionId.OrderOfKeepers));

        Assert.Equal(-290, system.ApplyRelationChange(FactionId.VoidSyndicate, FactionId.OrderOfKeepers, 60));
        Assert.Equal(FactionRelationStance.Neutral,
            system.GetRelationStance(FactionId.OrderOfKeepers, FactionId.VoidSyndicate));

        Assert.Equal(1000, system.ApplyRelationChange(FactionId.OrderOfKeepers, FactionId.VoidSyndicate, int.MaxValue));
        Assert.Equal(1000, system.GetRelation(FactionId.VoidSyndicate, FactionId.OrderOfKeepers));
        Assert.Equal(FactionRelationStance.Allied,
            system.GetRelationStance(FactionId.OrderOfKeepers, FactionId.VoidSyndicate));

        Assert.Equal(-1000, system.ApplyRelationChange(FactionId.VoidSyndicate, FactionId.OrderOfKeepers, int.MinValue));
        Assert.Equal(-1000, system.GetRelation(FactionId.OrderOfKeepers, FactionId.VoidSyndicate));
        Assert.Equal(FactionRelationStance.Hostile,
            system.GetRelationStance(FactionId.VoidSyndicate, FactionId.OrderOfKeepers));

        Assert.Equal(FactionState.MaxRelation,
            system.GetRelation(FactionId.FreeTradersGuild, FactionId.FreeTradersGuild));
        Assert.Throws<ArgumentException>(
            () => system.ApplyRelationChange(FactionId.FreeTradersGuild, FactionId.FreeTradersGuild, 1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.ApplyRelationChange((FactionId)99, FactionId.FreeTradersGuild, 1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.GetRelation(FactionId.FreeTradersGuild, (FactionId)42));
    }

    [Fact]
    public void TradeModifiers_ComputeReputationNicheTariffAndAvailability()
    {
        FactionSystem system = FactionSystem.Create(FactionTestKit.DefaultSeed);

        FactionTradeModifiers orderFavorite = system.GetTradeModifiers(FactionId.OrderOfKeepers, 16);
        Assert.Equal(FactionId.OrderOfKeepers, orderFavorite.Faction);
        Assert.Equal(16, orderFavorite.CommodityId);
        Assert.Equal("Ксено-артефакты", orderFavorite.CommodityName);
        Assert.True(orderFavorite.Available);
        Assert.True(orderFavorite.IsFavorite);
        Assert.False(orderFavorite.IsForbidden);
        Assert.False(orderFavorite.ForbiddenUnlocked);
        Assert.Equal(940, orderFavorite.BuyPricePermille);
        Assert.Equal(1040, orderFavorite.SellPricePermille);
        Assert.Equal(1100, orderFavorite.MissionRewardPermille);
        Assert.Equal(50, orderFavorite.TariffPermille);
        Assert.Equal(0, orderFavorite.ActivePriceBiasPermille);
        Assert.Equal(0, orderFavorite.ActiveMissionBiasPermille);
        Assert.Equal(0, orderFavorite.EffectiveReputation);
        Assert.Equal(ReputationTier.Neutral, orderFavorite.Tier);
        Assert.Equal("Мирянин", orderFavorite.RankTitle);

        FactionTradeModifiers orderPlain = system.GetTradeModifiers(FactionId.OrderOfKeepers, 12);
        Assert.True(orderPlain.Available);
        Assert.False(orderPlain.IsFavorite);
        Assert.False(orderPlain.IsForbidden);
        Assert.Equal(1000, orderPlain.BuyPricePermille);
        Assert.Equal(1000, orderPlain.SellPricePermille);
        Assert.Equal(1000, orderPlain.MissionRewardPermille);
        Assert.Equal(50, orderPlain.TariffPermille);

        FactionTradeModifiers orderForbidden = system.GetTradeModifiers(FactionId.OrderOfKeepers, 7);
        Assert.False(orderForbidden.Available);
        Assert.True(orderForbidden.IsForbidden);
        Assert.False(orderForbidden.ForbiddenUnlocked);
        Assert.Equal(1000, orderForbidden.BuyPricePermille);

        Assert.Equal(940, system.GetPriceModifier(FactionId.OrderOfKeepers, 16));
        Assert.Equal(1040, system.GetSellPriceModifier(FactionId.OrderOfKeepers, 16));
        Assert.Equal(1100, system.GetMissionRewardModifier(FactionId.OrderOfKeepers, 16));
        Assert.Equal(1000, system.GetPriceModifier(FactionId.OrderOfKeepers));
        Assert.Equal(1000, system.GetPriceModifier(FactionId.OrderOfKeepers, "player"));
        Assert.Equal(1000, system.GetPriceModifier(FactionId.OrderOfKeepers, "clan:new"));

        FactionTradeModifiers empireWeapon = system.GetTradeModifiers(FactionId.EmpireOfDawn, 10);
        Assert.Equal(930, empireWeapon.BuyPricePermille);
        Assert.Equal(1050, empireWeapon.SellPricePermille);
        Assert.Equal(1105, empireWeapon.MissionRewardPermille);
        Assert.Equal(150, empireWeapon.TariffPermille);
        Assert.Equal(50, empireWeapon.EffectiveReputation);
        Assert.Equal(ReputationTier.Neutral, empireWeapon.Tier);

        FactionTradeModifiers guildMachinery = system.GetTradeModifiers(FactionId.FreeTradersGuild, 8);
        Assert.True(guildMachinery.IsFavorite);
        Assert.True(guildMachinery.Available);
        Assert.Equal(916, guildMachinery.BuyPricePermille);
        Assert.Equal(1064, guildMachinery.SellPricePermille);
        Assert.Equal(1112, guildMachinery.MissionRewardPermille);
        Assert.Equal(20, guildMachinery.TariffPermille);
        Assert.Equal(ReputationTier.Neutral, guildMachinery.Tier);
        Assert.Equal("Вольный торговец", guildMachinery.RankTitle);

        FactionTradeModifiers rustWeapon = system.GetTradeModifiers(FactionId.RustRaiders, 10);
        Assert.True(rustWeapon.IsFavorite);
        Assert.Equal(1020, rustWeapon.BuyPricePermille);
        Assert.Equal(960, rustWeapon.SellPricePermille);
        Assert.Equal(1060, rustWeapon.MissionRewardPermille);
        Assert.Equal(200, rustWeapon.TariffPermille);
        Assert.Equal(ReputationTier.Hostile, rustWeapon.Tier);

        system.ApplyReputation(FactionId.OrderOfKeepers, 1000);
        FactionTradeModifiers honoredFavorite = system.GetTradeModifiers(FactionId.OrderOfKeepers, 16);
        Assert.Equal(740, honoredFavorite.BuyPricePermille);
        Assert.Equal(1240, honoredFavorite.SellPricePermille);
        Assert.Equal(1200, honoredFavorite.MissionRewardPermille);
        Assert.Equal(ReputationTier.Honored, honoredFavorite.Tier);

        system.ApplyReputation(FactionId.OrderOfKeepers, -2000);
        FactionTradeModifiers hatedFavorite = system.GetTradeModifiers(FactionId.OrderOfKeepers, 16);
        Assert.Equal(1140, hatedFavorite.BuyPricePermille);
        Assert.Equal(840, hatedFavorite.SellPricePermille);
        Assert.Equal(1000, hatedFavorite.MissionRewardPermille);
        Assert.Equal(ReputationTier.Hated, hatedFavorite.Tier);

        Assert.Throws<ArgumentOutOfRangeException>(() => system.GetTradeModifiers(FactionId.OrderOfKeepers, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.GetTradeModifiers(FactionId.OrderOfKeepers, CommodityCatalog.Count));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.GetTradeModifiers(FactionId.OrderOfKeepers, 0, null, new FactionSystemKey(-1, 0)));
    }

    [Fact]
    public void TradeModifiers_ReflectActiveEffectsAndExpire()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Blockade);
        Assert.Equal(FactionEventType.Blockade, instance.Type);
        FactionDefinition definition = FactionCatalog.GetById(instance.Faction);
        int commodityId = definition.FavoriteCommodities[0];

        FactionTradeModifiers before = system.GetTradeModifiers(instance.Faction, commodityId, null, instance.System);
        Assert.True(before.Available);
        Assert.Equal(0, before.ActivePriceBiasPermille);

        int obeyChoice = FactionTestKit.FindChoiceIndex(instance, "obey");
        FactionEventOutcome outcome = system.ResolveEventChoice(instance, obeyChoice);
        Assert.False(outcome.TimedOut);
        Assert.NotEqual(0UL, outcome.PolicyEffectId);
        Assert.True(outcome.PolicyEffectExpiresSecond > system.CurrentSecond);
        Assert.Single(system.State.ActiveEffects);

        FactionTradeModifiers blocked = system.GetTradeModifiers(instance.Faction, commodityId, null, instance.System);
        Assert.False(blocked.Available);
        Assert.Equal(100, blocked.ActivePriceBiasPermille);
        Assert.Equal(100, blocked.ActiveMissionBiasPermille);
        Assert.Equal(before.BuyPricePermille + 100, blocked.BuyPricePermille);
        Assert.Equal(before.SellPricePermille + 100, blocked.SellPricePermille);
        Assert.Equal(before.MissionRewardPermille + 100, blocked.MissionRewardPermille);
        Assert.Equal(Math.Min(1000, before.TariffPermille + 100), blocked.TariffPermille);

        FactionTradeModifiers otherSystem = system.GetTradeModifiers(instance.Faction, commodityId, null, FactionTestKit.SystemB);
        Assert.True(otherSystem.Available);
        Assert.Equal(before.BuyPricePermille, otherSystem.BuyPricePermille);
        Assert.Equal(0, otherSystem.ActivePriceBiasPermille);

        FactionTradeModifiers noSystem = system.GetTradeModifiers(instance.Faction, commodityId);
        Assert.True(noSystem.Available);
        Assert.Equal(before.BuyPricePermille, noSystem.BuyPricePermille);

        Assert.Throws<InvalidOperationException>(() => system.ResolveEventChoice(instance, 0));
        Assert.Equal(0, system.CurrentSecond);

        FactionAdvanceResult expired = system.AdvanceTo(outcome.PolicyEffectExpiresSecond);
        Assert.Equal(outcome.PolicyEffectExpiresSecond, expired.CurrentSecond);
        Assert.Empty(system.State.ActiveEffects);
        FactionTradeModifiers after = system.GetTradeModifiers(instance.Faction, commodityId, null, instance.System);
        Assert.True(after.Available);
        Assert.Equal(before.BuyPricePermille, after.BuyPricePermille);
        Assert.Equal(before.MissionRewardPermille, after.MissionRewardPermille);
        Assert.Equal(before.TariffPermille, after.TariffPermille);
    }

    [Fact]
    public void Schism_UnlocksForbiddenGoodsAndExpires()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Schism);
        Assert.True(FactionCatalog.GetById(instance.Faction).SchismProne);
        FactionDefinition definition = FactionCatalog.GetById(instance.Faction);
        int forbiddenId = definition.ForbiddenCommodities[0];
        Assert.Equal(7, forbiddenId);

        FactionTradeModifiers before = system.GetTradeModifiers(instance.Faction, forbiddenId, null, instance.System);
        Assert.False(before.Available);
        Assert.True(before.IsForbidden);
        Assert.False(before.ForbiddenUnlocked);

        int hereticChoice = FactionTestKit.FindChoiceIndex(instance, "heretics");
        FactionEventOutcome outcome = system.ResolveEventChoice(instance, hereticChoice);
        Assert.True(system.IsSchismActive(instance.Faction));
        Assert.NotEqual(0UL, outcome.PolicyEffectId);

        FactionTradeModifiers during = system.GetTradeModifiers(instance.Faction, forbiddenId, null, instance.System);
        Assert.True(during.Available);
        Assert.True(during.IsForbidden);
        Assert.True(during.ForbiddenUnlocked);
        Assert.Equal(70, during.ActivePriceBiasPermille);
        Assert.Equal(100, during.ActiveMissionBiasPermille);
        Assert.Equal(Math.Min(1000, definition.BaseTariffPermille + 120), during.TariffPermille);

        int favoriteId = definition.FavoriteCommodities[0];
        FactionTradeModifiers favorite = system.GetTradeModifiers(instance.Faction, favoriteId, null, instance.System);
        Assert.True(favorite.Available);
        Assert.False(favorite.ForbiddenUnlocked);
        Assert.Equal(70, favorite.ActivePriceBiasPermille);

        FactionId otherFaction = instance.Faction == FactionId.OrderOfKeepers
            ? FactionId.GreatArchitectCult
            : FactionId.OrderOfKeepers;
        FactionTradeModifiers other = system.GetTradeModifiers(otherFaction, forbiddenId, null, instance.System);
        Assert.False(other.Available);
        Assert.False(other.ForbiddenUnlocked);

        system.AdvanceTo(outcome.PolicyEffectExpiresSecond);
        Assert.False(system.IsSchismActive(instance.Faction));
        FactionTradeModifiers after = system.GetTradeModifiers(instance.Faction, forbiddenId, null, instance.System);
        Assert.False(after.Available);
        Assert.False(after.ForbiddenUnlocked);
        Assert.Equal(0, after.ActivePriceBiasPermille);
    }

    [Fact]
    public void GoldRush_AffectsOnlyChosenMetal()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.GoldRush);
        int prospectChoice = FactionTestKit.FindChoiceIndex(instance, "prospect");
        FactionEventOutcome outcome = system.ResolveEventChoice(instance, prospectChoice);
        Assert.NotEqual(0UL, outcome.PolicyEffectId);

        FactionPolicyEffect? effect = null;
        foreach (FactionPolicyEffect item in system.State.ActiveEffects)
        {
            if (item.EffectId == outcome.PolicyEffectId)
            {
                effect = item;
            }
        }

        Assert.NotNull(effect);
        int chosenMetal = effect!.CommodityId;
        Assert.Contains(chosenMetal, FactionCatalog.GoldRushCommodityIds);
        int otherMetal = -1;
        foreach (int id in FactionCatalog.GoldRushCommodityIds)
        {
            if (id != chosenMetal)
            {
                otherMetal = id;
                break;
            }
        }

        Assert.NotEqual(-1, otherMetal);
        FactionTradeModifiers chosen = system.GetTradeModifiers(instance.Faction, chosenMetal, null, instance.System);
        Assert.Equal(180, chosen.ActivePriceBiasPermille);
        Assert.Equal(120, chosen.ActiveMissionBiasPermille);
        FactionTradeModifiers other = system.GetTradeModifiers(instance.Faction, otherMetal, null, instance.System);
        Assert.Equal(0, other.ActivePriceBiasPermille);
        Assert.Equal(0, other.ActiveMissionBiasPermille);
        FactionTradeModifiers unrelated = system.GetTradeModifiers(instance.Faction, 0, null, instance.System);
        Assert.Equal(0, unrelated.ActivePriceBiasPermille);
        Assert.Equal(0, unrelated.ActiveMissionBiasPermille);
    }

    [Fact]
    public void ResolveEventChoice_RejectsInvalidArgumentsAndInactiveEvents()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Strike);
        Assert.Throws<ArgumentNullException>(() => system.ResolveEventChoice(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.ResolveEventChoice(instance, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.ResolveEventChoice(instance, instance.Choices.Count));
        FactionEventOutcome outcome = system.ResolveEventChoice(instance, 0);
        Assert.Equal(instance.Choices[0].Id, outcome.ChoiceId);
        Assert.Throws<InvalidOperationException>(() => system.ResolveEventChoice(instance, 0));
    }
}
