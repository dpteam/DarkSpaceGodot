using System;
using System.Collections.Generic;
using DarkSpace.Core.Cooking;
using DarkSpace.Core.Data;
using DarkSpace.Core.Gifting;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlanetsExtra;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты политики, генератора и сервиса ответных даров.</summary>
public sealed class GiftingReciprocalTests
{
    [Fact]
    public void Generator_SameInputs_IsDeterministic()
    {
        GiftRecipient recipient = GiftingTestKit.Tribal();
        ReciprocalGift first = ReciprocalGiftGenerator.Roll(
            GiftingTestKit.WorldSeed, recipient, 650, 120, 7, GiftingTestKit.StartSecond);
        ReciprocalGift second = ReciprocalGiftGenerator.Roll(
            GiftingTestKit.WorldSeed, recipient, 650, 120, 7, GiftingTestKit.StartSecond);
        Assert.Equal(GiftingTestKit.FormatGift(first), GiftingTestKit.FormatGift(second));
        Assert.NotEqual(0UL, first.Id);
        Assert.Equal(recipient.RecipientId, first.RecipientId);
        Assert.Equal(GiftingTestKit.StartSecond, first.CreatedAtSecond);
        Assert.Equal(GiftingTestKit.StartSecond, first.ReadyAtSecond);
    }

    [Fact]
    public void Generator_DifferentInputs_Differ()
    {
        GiftRecipient recipient = GiftingTestKit.Tribal();
        string baseline = GiftingTestKit.FormatGift(
            ReciprocalGiftGenerator.Roll(GiftingTestKit.WorldSeed, recipient, 650, 120, 7, 1000));
        string otherIndex = GiftingTestKit.FormatGift(
            ReciprocalGiftGenerator.Roll(GiftingTestKit.WorldSeed, recipient, 650, 120, 8, 1000));
        string otherSeed = GiftingTestKit.FormatGift(
            ReciprocalGiftGenerator.Roll(GiftingTestKit.WorldSeed + 99UL, recipient, 650, 120, 7, 1000));
        GiftRecipient otherRecipient = recipient with { RecipientId = recipient.RecipientId + 1UL };
        string otherId = GiftingTestKit.FormatGift(
            ReciprocalGiftGenerator.Roll(GiftingTestKit.WorldSeed, otherRecipient, 650, 120, 7, 1000));
        string otherSecond = GiftingTestKit.FormatGift(
            ReciprocalGiftGenerator.Roll(GiftingTestKit.WorldSeed, recipient, 650, 120, 7, 1001));
        Assert.NotEqual(baseline, otherIndex);
        Assert.NotEqual(baseline, otherSeed);
        Assert.NotEqual(baseline, otherId);
        Assert.NotEqual(baseline, otherSecond);
    }

    [Fact]
    public void Generator_Tribal_KindsAreSimpleAndReachNecklaceFruitCraft()
    {
        List<ReciprocalGift> gifts = GiftingTestKit.SampleRolls(GiftingTestKit.Tribal(), 260, 650, 120);
        var kinds = new HashSet<ReciprocalGiftKind>();
        foreach (ReciprocalGift gift in gifts)
        {
            kinds.Add(gift.Kind);
            Assert.NotEqual(ReciprocalGiftKind.Technology, gift.Kind);
            Assert.NotEqual(ReciprocalGiftKind.Blueprint, gift.Kind);
            Assert.NotEqual(ReciprocalGiftKind.Goods, gift.Kind);
            Assert.InRange(gift.QualityPermille, 100, 1000);
            Assert.True(gift.ValueCredits > 0);
            Assert.InRange(gift.Quantity, 1, 3);
            Assert.False(string.IsNullOrWhiteSpace(gift.Name));
            Assert.False(string.IsNullOrWhiteSpace(gift.Description));
            Assert.DoesNotContain("{", gift.Name + gift.Description, StringComparison.Ordinal);
        }

        Assert.Contains(ReciprocalGiftKind.Fruit, kinds);
        Assert.Contains(ReciprocalGiftKind.Herbs, kinds);
        Assert.Contains(ReciprocalGiftKind.Craft, kinds);
        Assert.Contains(ReciprocalGiftKind.Necklace, kinds);
        Assert.Contains(ReciprocalGiftKind.Amulet, kinds);
        Assert.Contains(ReciprocalGiftKind.Totem, kinds);
    }

    [Fact]
    public void Generator_Developed_KindsIncludeTechnologyBlueprintGoodsRecipeMapRumor()
    {
        List<ReciprocalGift> gifts = GiftingTestKit.SampleRolls(GiftingTestKit.Megacity(), 420, 700, 500);
        var kinds = new HashSet<ReciprocalGiftKind>();
        int advanced = 0;
        int simple = 0;
        foreach (ReciprocalGift gift in gifts)
        {
            kinds.Add(gift.Kind);
            if (gift.Kind is ReciprocalGiftKind.Technology or ReciprocalGiftKind.Blueprint or ReciprocalGiftKind.Goods)
            {
                advanced++;
            }

            if (gift.Kind is ReciprocalGiftKind.Fruit or ReciprocalGiftKind.Herbs)
            {
                simple++;
            }
        }

        Assert.Contains(ReciprocalGiftKind.Technology, kinds);
        Assert.Contains(ReciprocalGiftKind.Blueprint, kinds);
        Assert.Contains(ReciprocalGiftKind.Goods, kinds);
        Assert.Contains(ReciprocalGiftKind.Recipe, kinds);
        Assert.Contains(ReciprocalGiftKind.Map, kinds);
        Assert.Contains(ReciprocalGiftKind.Rumor, kinds);
        Assert.True(advanced > simple, $"Развитые должны чаще дарить технологии/чертежи/товары: {advanced} vs {simple}.");
    }

    [Fact]
    public void Generator_CollectibleNecklaces_HaveStoryPropertyAndQuality()
    {
        GiftRecipient recipient = GiftingTestKit.Megacity(generosity: 900);
        int collectibles = 0;
        for (int i = 0; i < 360; i++)
        {
            ReciprocalGift gift = ReciprocalGiftGenerator.Roll(
                GiftingTestKit.WorldSeed,
                recipient,
                900,
                5000,
                i,
                GiftingTestKit.StartSecond + i,
                GiftCategory.Jewelry);
            if (!gift.IsCollectible)
            {
                Assert.True(string.IsNullOrEmpty(gift.Story) || gift.Kind is ReciprocalGiftKind.Necklace or ReciprocalGiftKind.Amulet);
                continue;
            }

            collectibles++;
            Assert.Contains(gift.Kind, new[] { ReciprocalGiftKind.Necklace, ReciprocalGiftKind.Amulet });
            Assert.True(gift.IsRare);
            Assert.True(gift.Rarity >= ItemRarity.Rare);
            Assert.False(string.IsNullOrWhiteSpace(gift.Name));
            Assert.False(string.IsNullOrWhiteSpace(gift.Description));
            Assert.False(string.IsNullOrWhiteSpace(gift.Story));
            Assert.False(string.IsNullOrWhiteSpace(gift.PropertyText));
            Assert.True(gift.QualityPermille >= 600);
            Assert.True(gift.Quantity == 1);
            Assert.DoesNotContain("{", gift.Story + gift.PropertyText, StringComparison.Ordinal);
            Assert.DoesNotContain("{", gift.Description, StringComparison.Ordinal);
        }

        Assert.True(collectibles > 0, "Не встретилось ни одного коллекционного ожерелья/амулета.");
    }

    [Fact]
    public void Generator_AllRarities_AreReachable()
    {
        var rarities = new HashSet<ItemRarity>();
        for (int i = 0; i < 750; i++)
        {
            ReciprocalGift gift = ReciprocalGiftGenerator.Roll(
                GiftingTestKit.WorldSeed,
                GiftingTestKit.Megacity(),
                600,
                120,
                i,
                GiftingTestKit.StartSecond + i);
            rarities.Add(gift.Rarity);
        }

        foreach (ItemRarity rarity in Enum.GetValues<ItemRarity>())
        {
            Assert.Contains(rarity, rarities);
        }
    }

    [Fact]
    public void Generator_DataKinds_HavePayloadsAndInventoryLinks()
    {
        var byKind = new Dictionary<ReciprocalGiftKind, ReciprocalGift>();
        for (int i = 0; i < 700; i++)
        {
            ReciprocalGift gift = ReciprocalGiftGenerator.Roll(
                GiftingTestKit.WorldSeed,
                GiftingTestKit.Megacity(),
                700,
                500,
                i,
                GiftingTestKit.StartSecond + i);
            if (!byKind.ContainsKey(gift.Kind))
            {
                byKind[gift.Kind] = gift;
            }

            Assert.NotEqual(0UL, gift.Id);
            Assert.InRange(gift.Quantity, 1, 3);
            Assert.False(string.IsNullOrWhiteSpace(gift.Name));
            Assert.False(string.IsNullOrWhiteSpace(gift.Description));
            Assert.DoesNotContain("{", gift.Name + gift.Description + gift.Payload, StringComparison.Ordinal);
        }

        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Recipe));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Map));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Rumor));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Blueprint));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Technology));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Fruit));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Herbs));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Goods));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Craft));
        Assert.True(byKind.ContainsKey(ReciprocalGiftKind.Totem));

        ReciprocalGift recipe = byKind[ReciprocalGiftKind.Recipe];
        Assert.NotNull(CookingRecipeCatalog.Find(recipe.Payload));
        Assert.Contains("Рецепт", recipe.Name, StringComparison.Ordinal);

        Assert.Contains("Карта", byKind[ReciprocalGiftKind.Map].Payload, StringComparison.Ordinal);
        Assert.Contains("Слух", byKind[ReciprocalGiftKind.Rumor].Payload, StringComparison.Ordinal);
        Assert.Contains("Схема", byKind[ReciprocalGiftKind.Blueprint].Payload, StringComparison.Ordinal);
        Assert.Contains("Технология", byKind[ReciprocalGiftKind.Technology].Payload, StringComparison.Ordinal);

        Assert.Equal(ItemDefs.PlantFoodId, byKind[ReciprocalGiftKind.Fruit].ItemId);
        Assert.Equal(ItemDefs.PlantsId, byKind[ReciprocalGiftKind.Herbs].ItemId);
        Assert.Equal(ItemDefs.WoodId, byKind[ReciprocalGiftKind.Craft].ItemId);
        Assert.Equal(ItemDefs.WoodId, byKind[ReciprocalGiftKind.Totem].ItemId);
        int goodsId = byKind[ReciprocalGiftKind.Goods].ItemId;
        Assert.NotEqual(0, goodsId);
        Assert.True(ItemDefs.TryGet(goodsId, out _));
        Assert.Equal(0, byKind[ReciprocalGiftKind.Technology].ItemId);
    }

    [Fact]
    public void Generator_Delivery_AllModesReachableAndDeterministic()
    {
        GiftRecipient[] recipients =
        [
            GiftingTestKit.Tribal(),
            GiftingTestKit.Modern(),
            GiftingTestKit.Megacity(),
            GiftingTestKit.Dome(),
            GiftingTestKit.Floating(),
            GiftingTestKit.Orbital(),
            GiftingTestKit.Asteroid(),
            GiftingTestKit.Devout(),
            GiftingTestKit.Warlike(),
        ];
        var modes = new HashSet<ReciprocalGiftDelivery>();
        foreach (GiftRecipient recipient in recipients)
        {
            for (int i = 0; i < 60; i++)
            {
                ReciprocalGift gift = ReciprocalGiftGenerator.Roll(
                    GiftingTestKit.WorldSeed,
                    recipient,
                    600,
                    100,
                    i,
                    GiftingTestKit.StartSecond + i);
                Assert.True(Enum.IsDefined(gift.Delivery));
                modes.Add(gift.Delivery);
            }
        }

        Assert.Contains(ReciprocalGiftDelivery.ToShip, modes);
        Assert.Contains(ReciprocalGiftDelivery.AtEntrance, modes);
        Assert.Contains(ReciprocalGiftDelivery.InHands, modes);
    }

    [Fact]
    public void Generator_TriggerCategory_ChangesKindDistribution()
    {
        GiftRecipient recipient = GiftingTestKit.Megacity(id: 3101UL);
        int differing = 0;
        int artifactJewelry = 0;
        int foodJewelry = 0;
        for (int i = 0; i < 240; i++)
        {
            ReciprocalGift artifactTrigger = ReciprocalGiftGenerator.Roll(
                GiftingTestKit.WorldSeed, recipient, 650, 200, i, GiftingTestKit.StartSecond + i, GiftCategory.Artifacts);
            ReciprocalGift foodTrigger = ReciprocalGiftGenerator.Roll(
                GiftingTestKit.WorldSeed, recipient, 650, 200, i, GiftingTestKit.StartSecond + i, GiftCategory.Food);
            if (artifactTrigger.Kind != foodTrigger.Kind)
            {
                differing++;
            }

            if (artifactTrigger.Kind is ReciprocalGiftKind.Necklace or ReciprocalGiftKind.Amulet)
            {
                artifactJewelry++;
            }

            if (foodTrigger.Kind is ReciprocalGiftKind.Necklace or ReciprocalGiftKind.Amulet)
            {
                foodJewelry++;
            }
        }

        Assert.True(differing > 0, "Категория подарка-повода не повлияла на выбор ответного дара.");
        Assert.True(artifactJewelry > foodJewelry, $"{artifactJewelry} vs {foodJewelry}");
    }

    [Fact]
    public void Generator_NullRecipient_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => ReciprocalGiftGenerator.Roll(GiftingTestKit.WorldSeed, null!, 500, 100, 0, 0));
    }

    [Fact]
    public void Policy_ValidateAndClamped()
    {
        ReciprocalGiftPolicy.Default.Validate();
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReciprocalGiftPolicy { ForgetAfterSeconds = -1 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReciprocalGiftPolicy { DelaySeconds = ReciprocalGiftPolicy.MaxSupportedSeconds + 1 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReciprocalGiftPolicy { MaxPendingPerRecipient = 999 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReciprocalGiftPolicy { BaseReturnPermille = 3000 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReciprocalGiftPolicy { HostileReputationThreshold = 0, LowReputationThreshold = -300 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReciprocalGiftPolicy { QueueCostPrimitive = 0 }.Validate());

        var wild = new ReciprocalGiftPolicy
        {
            ForgetAfterSeconds = -10,
            DelaySeconds = ReciprocalGiftPolicy.MaxSupportedSeconds + 100,
            CooldownSeconds = -5,
            MaxPendingPerRecipient = 999,
            MaxRecipients = 999,
            MaxHistoryPerRecipient = 999,
            MaxCollectionEntries = 999,
            BaseReturnPermille = -1,
            BaseBudgetBonusCredits = 99999,
            HostileReputationThreshold = 50,
            LowReputationThreshold = -5000,
            ForgetReputationThreshold = 50,
            MaxBudgetCredits = 99_999_999,
            QueueCostPrimitive = 0,
            QueueCostDeveloping = 999_999,
            QueueCostDeveloped = -1,
            QueueCostTranscendent = 0,
        };
        ReciprocalGiftPolicy clamped = wild.Clamped();
        clamped.Validate();
        Assert.Equal(0L, clamped.ForgetAfterSeconds);
        Assert.Equal(ReciprocalGiftPolicy.MaxSupportedSeconds, clamped.DelaySeconds);
        Assert.Equal(0L, clamped.CooldownSeconds);
        Assert.Equal(ReciprocalGiftPolicy.MaxSupportedPendingPerRecipient, clamped.MaxPendingPerRecipient);
        Assert.Equal(ReciprocalGiftPolicy.MaxSupportedRecipients, clamped.MaxRecipients);
        Assert.Equal(ReciprocalGiftPolicy.MaxSupportedHistoryPerRecipient, clamped.MaxHistoryPerRecipient);
        Assert.Equal(ReciprocalGiftPolicy.MaxSupportedCollectionEntries, clamped.MaxCollectionEntries);
        Assert.Equal(0, clamped.BaseReturnPermille);
        Assert.Equal(1000, clamped.BaseBudgetBonusCredits);
        Assert.Equal(0, clamped.HostileReputationThreshold);
        Assert.Equal(0, clamped.LowReputationThreshold);
        Assert.Equal(0, clamped.ForgetReputationThreshold);
        Assert.Equal(1_000_000, clamped.MaxBudgetCredits);
        Assert.Equal(1, clamped.QueueCostPrimitive);
        Assert.Equal(100_000, clamped.QueueCostDeveloping);
        Assert.Equal(1, clamped.QueueCostDeveloped);
        Assert.Equal(1, clamped.QueueCostTranscendent);

        ReciprocalGiftPolicy twice = clamped.Clamped();
        Assert.Equal(clamped.DelaySeconds, twice.DelaySeconds);
        Assert.Equal(clamped.MaxPendingPerRecipient, twice.MaxPendingPerRecipient);
        Assert.Equal(clamped.HostileReputationThreshold, twice.HostileReputationThreshold);
        Assert.Equal(clamped.QueueCostDeveloping, twice.QueueCostDeveloping);
    }

    [Fact]
    public void Policy_BudgetDelayForgetAndThresholds()
    {
        ReciprocalGiftPolicy policy = ReciprocalGiftPolicy.Default;
        Assert.Equal(policy.QueueCostPrimitive, policy.QueueCostFor(GiftTechBand.Primitive));
        Assert.Equal(policy.QueueCostDeveloping, policy.QueueCostFor(GiftTechBand.Developing));
        Assert.Equal(policy.QueueCostDeveloped, policy.QueueCostFor(GiftTechBand.Developed));
        Assert.Equal(policy.QueueCostTranscendent, policy.QueueCostFor(GiftTechBand.Transcendent));

        Assert.Equal(policy.BaseBudgetBonusCredits, policy.BudgetIncrement(0, 0));
        Assert.Equal(970, policy.BudgetIncrement(1000, 1000));
        Assert.Equal(720, policy.BudgetIncrement(1000, 0));
        Assert.Equal(policy.MaxBudgetCredits, policy.BudgetIncrement(1_000_000, 1000));
        Assert.Equal(policy.MaxBudgetCredits, policy.ClampBudget(policy.MaxBudgetCredits + 10));
        Assert.Equal(0, policy.ClampBudget(-50));

        Assert.Equal(1_900L, policy.ReadyAt(1_000L));
        Assert.Equal(long.MaxValue, policy.ReadyAt(long.MaxValue - 10L));

        var shortPolicy = new ReciprocalGiftPolicy { ForgetAfterSeconds = 1_000L };
        Assert.False(shortPolicy.ShouldForgetByAbsence(2_000L, 1_000L));
        Assert.True(shortPolicy.ShouldForgetByAbsence(2_001L, 1_000L));
        Assert.False(shortPolicy.ShouldForgetByAbsence(900L, 1_000L));

        Assert.True(policy.ShouldForgetByReputation(-401));
        Assert.False(policy.ShouldForgetByReputation(-400));
        Assert.True(policy.IsHostile(-600));
        Assert.False(policy.IsHostile(-599));
        Assert.True(policy.IsLowReputation(-300));
        Assert.False(policy.IsLowReputation(-299));

        Assert.False(policy.CooldownElapsed(1_599L, 1_000L));
        Assert.True(policy.CooldownElapsed(1_600L, 1_000L));
        Assert.True(policy.CooldownElapsed(0L, -1L));
    }

    [Fact]
    public void Service_GiveQueuesReciprocal_NotCollectibleBeforeReady()
    {
        var service = new GiftService(
            GiftingTestKit.WorldSeed,
            policy: GiftingTestKit.FastPolicy(delaySeconds: 100, cooldownSeconds: 0, forgetAfterSeconds: 10_000));
        GiftEvaluation evaluation = service.Give(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), GiftingTestKit.StartSecond));
        Assert.Equal(GiftOutcome.Delighted, evaluation.Outcome);
        Assert.True(evaluation.ReciprocalQueued);
        Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        Assert.NotNull(entry);
        Assert.Single(entry!.Pending);
        Assert.Equal(GiftingTestKit.StartSecond, entry.Pending[0].CreatedAtSecond);
        Assert.Equal(GiftingTestKit.StartSecond + 100, entry.Pending[0].ReadyAtSecond);

        GiftCollectResult early = service.Collect(1001UL, GiftingTestKit.StartSecond + 99);
        Assert.False(early.Any);
        Assert.Empty(early.Gifts);
        Assert.Single(entry.Pending);

        GiftCollectResult ready = service.Collect(1001UL, GiftingTestKit.StartSecond + 100);
        Assert.True(ready.Any);
        Assert.Single(ready.Gifts);
        Assert.Empty(entry.Pending);
        Assert.Single(service.State.Collection.Gifts);
        Assert.Equal(1, service.State.Stats.ReciprocalQueued);
        Assert.Equal(1, service.State.Stats.ReciprocalCollected);
    }

    [Fact]
    public void Service_Collect_ReturnsReadyGift_AndUpdatesStatsAndCollection()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        ReciprocalGift queued = entry!.Pending[0];
        GiftCollectResult result = service.Collect(1001UL, 1_000L);
        Assert.True(result.Any);
        Assert.Equal(1001UL, result.RecipientId);
        Assert.Equal(1_000L, result.GameSecond);
        Assert.Equal(queued.ValueCredits, result.TotalValueCredits);
        Assert.Equal(GiftingTestKit.FormatGift(queued), GiftingTestKit.FormatGift(result.Gifts[0].Gift));
        Assert.Equal(1_000L, result.Gifts[0].CollectedAtSecond);
        Assert.Equal(1_000L, entry.LastReciprocalSecond);
        Assert.Equal(1_000L, entry.LastVisitSecond);
        Assert.Contains(entry.History, item => item.Kind == GiftLedgerEventKind.Collected);
        Assert.False(string.IsNullOrWhiteSpace(result.Summary));
    }

    [Fact]
    public void Service_Collect_PreferredDelivery_Overrides()
    {
        foreach (ReciprocalGiftDelivery preferred in Enum.GetValues<ReciprocalGiftDelivery>())
        {
            var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
            service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
            GiftCollectResult result = service.Collect(1001UL, 1_000L, preferred);
            Assert.True(result.Any);
            Assert.Equal(preferred, result.Gifts[0].Delivery);
        }

        var defaultService = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        defaultService.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        Assert.True(defaultService.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        ReciprocalGiftDelivery rolled = entry!.Pending[0].Delivery;
        GiftCollectResult defaultResult = defaultService.Collect(1001UL, 1_000L);
        Assert.Equal(rolled, defaultResult.Gifts[0].Delivery);
    }

    [Fact]
    public void Service_Accumulation_RespectsMaxPending()
    {
        var policy = GiftingTestKit.FastPolicy(
            delaySeconds: 100_000,
            cooldownSeconds: 0,
            maxPending: 2);
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: policy);
        for (int i = 0; i < 5; i++)
        {
            GiftEvaluation evaluation = service.Give(
                GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L + i));
            Assert.Equal(GiftOutcome.Delighted, evaluation.Outcome);
        }

        Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        Assert.NotNull(entry);
        Assert.Equal(2, entry!.Pending.Count);
        Assert.NotEqual(entry.Pending[0].Id, entry.Pending[1].Id);
        Assert.Equal(2, service.State.Stats.ReciprocalQueued);
        int increment = ReciprocalGiftPolicy.Default.BudgetIncrement(
            GiftingTestKit.Water().EffectiveValueCredits,
            500);
        Assert.Equal((5 * increment) - (2 * policy.QueueCostPrimitive), entry.ReciprocityBudgetCredits);
    }

    [Fact]
    public void Service_Tick_RespectsCooldown_AndQueuesFromAccumulatedBudget()
    {
        var policy = GiftingTestKit.FastPolicy(
            delaySeconds: 0,
            cooldownSeconds: 60,
            forgetAfterSeconds: 100_000,
            maxPending: 4);
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: policy);
        for (int i = 0; i < 3; i++)
        {
            service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        }

        Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        Assert.NotNull(entry);
        Assert.Single(entry!.Pending);
        int increment = ReciprocalGiftPolicy.Default.BudgetIncrement(
            GiftingTestKit.Water().EffectiveValueCredits,
            500);
        Assert.Equal((3 * increment) - policy.QueueCostPrimitive, entry.ReciprocityBudgetCredits);

        GiftCollectResult collect = service.Collect(1001UL, 1_001L);
        Assert.Single(collect.Gifts);
        Assert.Empty(entry.Pending);

        GiftTickResult tooEarly = service.Tick(1_020L);
        Assert.Equal(0, tooEarly.QueuedGifts);
        Assert.Empty(entry.Pending);

        GiftTickResult first = service.Tick(1_060L);
        Assert.Equal(1, first.QueuedGifts);
        Assert.Equal(1, first.ReadyGifts);
        Assert.Single(entry.Pending);
        Assert.Equal((3 * increment) - (2 * policy.QueueCostPrimitive), entry.ReciprocityBudgetCredits);

        GiftTickResult cooldown = service.Tick(1_065L);
        Assert.Equal(0, cooldown.QueuedGifts);

        GiftTickResult second = service.Tick(1_120L);
        Assert.Equal(1, second.QueuedGifts);
        Assert.Equal(2, second.ReadyGifts);
        Assert.Equal(2, entry.Pending.Count);

        GiftTickResult third = service.Tick(1_180L);
        Assert.Equal(1, third.QueuedGifts);
        Assert.Equal(3, entry.Pending.Count);
        Assert.Equal((3 * increment) - (4 * policy.QueueCostPrimitive), entry.ReciprocityBudgetCredits);

        GiftTickResult empty = service.Tick(1_240L);
        Assert.Equal(0, empty.QueuedGifts);
        Assert.Equal(3, entry.Pending.Count);
    }

    [Fact]
    public void Service_Forgetting_ByAbsence_DropsPending()
    {
        var policy = GiftingTestKit.FastPolicy(
            delaySeconds: 0,
            cooldownSeconds: 0,
            forgetAfterSeconds: 100);
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: policy);
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        Assert.Single(entry!.Pending);

        GiftTickResult notYet = service.Tick(1_050L);
        Assert.Equal(0, notYet.ForgottenRecipients);
        Assert.Single(entry.Pending);

        GiftTickResult forgotten = service.Tick(1_200L);
        Assert.Equal(1, forgotten.ForgottenRecipients);
        Assert.Equal(1, forgotten.DroppedGifts);
        Assert.True(forgotten.Changed);
        Assert.Empty(entry.Pending);
        Assert.Equal(0, entry.GratitudePermille);
        Assert.Equal(0, entry.ReciprocityBudgetCredits);
        Assert.Equal(1, service.State.Stats.MemoriesForgotten);
        Assert.Contains(entry.History, item => item.Kind == GiftLedgerEventKind.Forgotten);

        GiftCollectResult empty = service.Collect(1001UL, 1_200L);
        Assert.False(empty.Any);

        GiftTickResult again = service.Tick(1_300L);
        Assert.Equal(0, again.ForgottenRecipients);
        Assert.Equal(0, again.DroppedGifts);
    }

    [Fact]
    public void Service_Forgetting_ByReputation_DropsPending()
    {
        var policy = GiftingTestKit.FastPolicy(
            delaySeconds: 0,
            cooldownSeconds: 0,
            forgetAfterSeconds: 100_000,
            forgetReputationThreshold: -400);
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: policy);
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        entry!.LastReputationPermille = -500;

        GiftTickResult worsened = service.Tick(1_100L);
        Assert.Equal(1, worsened.RelationsWorsened);
        Assert.Equal(1, worsened.DroppedGifts);
        Assert.Equal(0, worsened.ForgottenRecipients);
        Assert.Empty(entry.Pending);
        Assert.Equal(0, entry.GratitudePermille);
        Assert.Equal(1, service.State.Stats.RelationsWorsened);
        Assert.Contains(entry.History, item => item.Kind == GiftLedgerEventKind.RelationsWorsened);

        GiftTickResult again = service.Tick(1_200L);
        Assert.Equal(0, again.RelationsWorsened);
        Assert.Equal(0, again.DroppedGifts);
    }

    [Fact]
    public void Service_RefusedGift_DoesNotCreateLedger()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation spoiled = service.Give(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(freshness: 10), 1_000L));
        GiftEvaluation ruins = service.Give(
            GiftingTestKit.Offer(GiftingTestKit.Ruined(), GiftingTestKit.Water(), 1_000L));
        Assert.Equal(GiftOutcome.Refused, spoiled.Outcome);
        Assert.Equal(GiftOutcome.Refused, ruins.Outcome);
        Assert.Equal(0, service.State.Ledger.Count);
        Assert.Equal(2, service.State.Stats.GiftsOffered);
        Assert.Equal(2, service.State.Stats.GiftsRefused);
        Assert.Equal(0, service.State.Stats.ReciprocalQueued);
        Assert.Equal(0, service.State.Collection.Count);
    }

    [Fact]
    public void Service_Collect_UnknownRecipient_ReturnsEmpty()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftCollectResult result = service.Collect(424242UL, 1_500L);
        Assert.False(result.Any);
        Assert.Equal(0, result.Count);
        Assert.Empty(result.Gifts);
        Assert.Equal(0, result.TotalValueCredits);
        Assert.Equal(424242UL, result.RecipientId);
        Assert.Equal(1_500L, result.GameSecond);
        Assert.False(string.IsNullOrWhiteSpace(result.Summary));
    }

    [Fact]
    public void Service_Collect_AppliesReputationBonusAndCollectionValuation()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        ReciprocalGift gift = entry!.Pending[0];
        int reputationBefore = entry.LastReputationPermille;
        long earnedBefore = service.State.Stats.ReputationEarned;

        GiftCollectResult result = service.Collect(1001UL, 1_000L);
        Assert.Equal(gift.ReputationBonus, result.Gifts[0].ReputationDelta);
        Assert.Equal(
            Math.Clamp(reputationBefore + gift.ReputationBonus, -1000, 1000),
            entry.LastReputationPermille);
        Assert.Equal(earnedBefore + gift.ReputationBonus, service.State.Stats.ReputationEarned);
        Assert.NotNull(service.State.Collection.Find(gift.Id));
        Assert.True(service.State.Collection.Contains(gift.Id));
        Assert.Equal(gift.ValueCredits, service.State.Collection.TotalValueCredits);
        Assert.Equal(service.State.Collection.TotalValueCredits * 3 / 5, service.State.Collection.TradeInValueCredits);
        Assert.Equal(gift.IsCollectible ? 1 : 0, service.State.Collection.CollectibleCount);
        Assert.Equal(gift.IsRare ? 1 : 0, service.State.Collection.RareCount);
    }

    [Fact]
    public void Service_Update_IsIdempotent_WhenNothingDue()
    {
        var service = new GiftService(
            GiftingTestKit.WorldSeed,
            policy: GiftingTestKit.FastPolicy(delaySeconds: 0, cooldownSeconds: 0));
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        GiftTickResult first = service.Update(1_000L);
        Assert.False(first.Changed);
        Assert.Equal(0, first.QueuedGifts);
        Assert.Equal(0, first.ForgottenRecipients);
        Assert.Equal(0, first.PrunedEntries);
        GiftTickResult second = service.Update(1_000L);
        Assert.False(second.Changed);
        Assert.Equal(first.Summary, second.Summary);
    }

    [Fact]
    public void Service_SettlementFlow_WithGeneratedSettlement()
    {
        SettlementInstance? settlement = null;
        var config = new PlanetsExtraConfig
        {
            SettlementChanceBasisPoints = 10000,
            MaxSettlementsPerBody = 2,
        };
        for (int body = 0; body < 40 && settlement is null; body++)
        {
            IReadOnlyList<SettlementInstance> list = SettlementGenerator.GenerateForBody(
                GiftingTestKit.WorldSeed, 0, 5, body, PlanetType.Oceanic, true, false, config);
            foreach (SettlementInstance item in list)
            {
                if (item.Kind == SettlementKind.Tribal)
                {
                    settlement = item;
                    break;
                }
            }
        }

        Assert.NotNull(settlement);
        GiftRecipient recipient = GiftRecipient.FromSettlement(settlement!);
        var service = new GiftService(
            GiftingTestKit.WorldSeed,
            policy: GiftingTestKit.FastPolicy(delaySeconds: 10, cooldownSeconds: 0));
        GiftEvaluation evaluation = service.Give(
            GiftingTestKit.Offer(recipient, GiftingTestKit.Water(), 2_000L));
        Assert.Equal(GiftOutcome.Delighted, evaluation.Outcome);
        Assert.True(evaluation.ReciprocalQueued);
        Assert.False(string.IsNullOrWhiteSpace(evaluation.Reaction.SpeakerRole));
        Assert.False(string.IsNullOrWhiteSpace(evaluation.Reaction.Text));
        Assert.DoesNotContain("{", evaluation.Reaction.Text, StringComparison.Ordinal);
        Assert.Contains(settlement!.Name, evaluation.DiaryEntry, StringComparison.Ordinal);
        Assert.Contains("Вода", evaluation.DiaryEntry, StringComparison.Ordinal);
        Assert.Contains(settlement.SocialNetworkName, evaluation.MediaHeadline, StringComparison.Ordinal);

        GiftCollectResult collect = service.Collect(recipient, 2_010L);
        Assert.True(collect.Any);
        Assert.Equal(settlement.Id, collect.Gifts[0].Gift.RecipientId);
        Assert.True(Enum.IsDefined(collect.Gifts[0].Gift.Kind));
        Assert.False(string.IsNullOrWhiteSpace(collect.Gifts[0].Gift.Name));
        Assert.False(string.IsNullOrWhiteSpace(collect.Gifts[0].Gift.Description));
        Assert.Single(service.State.Collection.Gifts);
    }

    [Fact]
    public void Service_TwoServices_SameSequence_SameJson()
    {
        static (string Json, string Evaluations) RunSequence()
        {
            var service = new GiftService(
                GiftingTestKit.WorldSeed,
                policy: GiftingTestKit.FastPolicy(delaySeconds: 0, cooldownSeconds: 0, maxPending: 4));
            var evaluations = new List<string>();
            evaluations.Add(GiftingTestKit.FormatEvaluation(service.Give(
                GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L))));
            evaluations.Add(GiftingTestKit.FormatEvaluation(service.Give(
                GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Fruit(), 1_010L))));
            evaluations.Add(GiftingTestKit.FormatEvaluation(service.Give(
                GiftingTestKit.Offer(GiftingTestKit.Megacity(), GiftingTestKit.Artifact(), 1_020L))));
            service.Tick(1_050L);
            GiftCollectResult collect = service.Collect(1001UL, 1_100L);
            evaluations.Add(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"collect:{collect.Count}:{collect.TotalValueCredits}"));
            evaluations.Add(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"collect2:{service.Collect(3001UL, 1_100L).Count}"));
            return (GiftSaveState.ToJson(service.State), string.Join("|", evaluations));
        }

        (string jsonA, string evalA) = RunSequence();
        (string jsonB, string evalB) = RunSequence();
        Assert.Equal(jsonA, jsonB);
        Assert.Equal(evalA, evalB);
        Assert.NotEqual(string.Empty, jsonA);
    }
}
