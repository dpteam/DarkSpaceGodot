using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного генератора контрактов «Смена».</summary>
public sealed class MissionGeneratorTests
{
    private static StarSystemModel StationModel(out ulong seed, out int systemIndex)
    {
        (seed, systemIndex) = M0TestKit.StationWorld();
        return StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(seed, 0), systemIndex);
    }

    private static void AssertOffersDiffer(IReadOnlyList<MissionOffer> left, IReadOnlyList<MissionOffer> right)
    {
        bool different = left.Count != right.Count;
        if (!different)
        {
            for (int i = 0; i < left.Count; i++)
            {
                if (left[i] != right[i])
                {
                    different = true;
                    break;
                }
            }
        }

        Assert.True(different, "Предложения должны различаться.");
    }

    [Fact]
    public void GenerateOffers_SameArguments_AreDeterministicAndStablePerOfferIndex()
    {
        StarSystemModel model = StationModel(out ulong seed, out int systemIndex);
        IReadOnlyList<MissionOffer> first = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 0, 0, model);
        IReadOnlyList<MissionOffer> second = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 0, 0, model);

        Assert.Equal(MissionGenerator.OfferCount, first.Count);
        Assert.Equal(first, second);
        for (int slot = 0; slot < first.Count; slot++)
        {
            Assert.Equal(slot, first[slot].OfferIndex);
            Assert.Equal(first[slot], MissionGenerator.GenerateOffer(seed, 0, systemIndex, 0, slot, model));
        }

        // Соседняя доска переиспользует предложения с теми же абсолютными индексами.
        IReadOnlyList<MissionOffer> nextBoard = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 0, 1, model);
        Assert.Equal(1, nextBoard[0].OfferIndex);
        Assert.Equal(first[1], nextBoard[0]);
        Assert.Equal(first[2], nextBoard[1]);
    }

    [Fact]
    public void GenerateOffers_DifferentRunSeedOrCursor_ChangesOffers()
    {
        StarSystemModel model = StationModel(out ulong seed, out int systemIndex);
        IReadOnlyList<MissionOffer> baseline = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 0, 0, model);
        IReadOnlyList<MissionOffer> nextRun = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 1, 0, model);
        IReadOnlyList<MissionOffer> nextCursor = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 0, 3, model);
        IReadOnlyList<MissionOffer> otherSeed = MissionGenerator.GenerateOffers(seed + 1UL, 0, systemIndex, 0, 0, model);

        AssertOffersDiffer(baseline, nextRun);
        AssertOffersDiffer(baseline, nextCursor);
        AssertOffersDiffer(baseline, otherSeed);
    }

    [Fact]
    public void GenerateOffers_BoardContainsAllThreeTypes_AndTargetsAreWithinSystem()
    {
        StarSystemModel model = StationModel(out ulong seed, out int systemIndex);
        for (int runIndex = 0; runIndex < 4; runIndex++)
        {
            for (int cursor = 0; cursor <= 6; cursor += 3)
            {
                IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(seed, 0, systemIndex, runIndex, cursor, model);
                Assert.Equal(3, offers.Count);
                var types = new HashSet<MissionType>();
                foreach (MissionOffer offer in offers)
                {
                    types.Add(offer.Type);
                    Assert.InRange(offer.TargetBodyIndex, 0, Math.Min(model.BodyCount - 1, MissionGenerator.MaxTargetBodyIndex));
                    Assert.Equal(model.System.ControllingFaction, offer.Faction);
                    Assert.False(string.IsNullOrWhiteSpace(offer.Title));
                    Assert.False(string.IsNullOrWhiteSpace(offer.Summary));
                    Assert.Contains(offer.TargetPlanetName, offer.Summary);
                    if (offer.Type is MissionType.Delivery or MissionType.Supply)
                    {
                        Assert.NotEqual(PlanetType.GasGiant, model.Body(offer.TargetBodyIndex).Planet.Type);
                    }
                }

                Assert.Contains(MissionType.Delivery, types);
                Assert.Contains(MissionType.Survey, types);
                Assert.Contains(MissionType.Supply, types);
            }
        }
    }

    [Fact]
    public void GenerateOffers_RewardsReputationDeadlinesAndCargo_AreInDocumentedRanges()
    {
        StarSystemModel model = StationModel(out ulong seed, out int systemIndex);
        var market = new StationMarket(model.System.Economy, model.System.Seed);
        for (int runIndex = 0; runIndex < 12; runIndex++)
        {
            for (int cursor = 0; cursor <= 9; cursor += 3)
            {
                foreach (MissionOffer offer in MissionGenerator.GenerateOffers(seed, 0, systemIndex, runIndex, cursor, model))
                {
                    switch (offer.Type)
                    {
                        case MissionType.Delivery:
                            Assert.InRange(offer.RewardCredits, MissionGenerator.DeliveryMinReward, MissionGenerator.DeliveryMaxReward);
                            Assert.InRange(offer.RewardReputation, MissionGenerator.DeliveryRepMin, MissionGenerator.DeliveryRepMax);
                            Assert.InRange(offer.DeadlineSeconds, 150.0, 300.0);
                            Assert.Equal(0.0, offer.HoldSeconds);
                            Assert.InRange(offer.Quantity, 1, 10);
                            Assert.InRange(offer.CommodityId, 0, CommodityCatalog.Count - 1);
                            break;
                        case MissionType.Survey:
                            Assert.InRange(offer.RewardCredits, MissionGenerator.SurveyMinReward, MissionGenerator.SurveyMaxReward);
                            Assert.InRange(offer.RewardReputation, MissionGenerator.SurveyRepMin, MissionGenerator.SurveyRepMax);
                            Assert.InRange(offer.DeadlineSeconds, 180.0, 330.0);
                            Assert.Equal(WorldSimulation.SurveyHoldSeconds, offer.HoldSeconds);
                            Assert.Equal(-1, offer.CommodityId);
                            Assert.Equal(0, offer.Quantity);
                            break;
                        case MissionType.Supply:
                            Assert.InRange(offer.RewardCredits, MissionGenerator.SupplyMinReward, MissionGenerator.SupplyMaxReward);
                            Assert.InRange(offer.RewardReputation, MissionGenerator.DeliveryRepMin, MissionGenerator.DeliveryRepMax);
                            Assert.InRange(offer.DeadlineSeconds, 240.0, 360.0);
                            Assert.Equal(0.0, offer.HoldSeconds);
                            Assert.InRange(offer.CommodityId, 0, CommodityCatalog.Count - 1);
                            Assert.InRange(offer.Quantity, 1, 10);
                            Assert.True(market.Stock(offer.CommodityId) >= offer.Quantity,
                                "Запас станции должен покрывать количество контракта.");
                            long cost = (long)market.BuyPrice(offer.CommodityId) * offer.Quantity;
                            Assert.True(cost <= MissionGenerator.SupplyPurchaseBudgetCredits,
                                $"Закупка снабжения должна укладываться в бюджет: {cost}");
                            Assert.True(cost < WorldSimulation.StartingCredits);
                            break;
                    }
                }
            }
        }
    }

    [Fact]
    public void GenerateOffers_FarOrbitTargets_AverageDeadlineIsLarger()
    {
        StarSystemModel model = StationModel(out ulong seed, out int systemIndex);
        var samples = new List<(double Orbit, double Deadline)>();
        for (int runIndex = 0; runIndex < 60; runIndex++)
        {
            for (int offerIndex = 0; offerIndex < 18; offerIndex++)
            {
                MissionOffer offer = MissionGenerator.GenerateOffer(seed, 0, systemIndex, runIndex, offerIndex, model);
                if (offer.Type == MissionType.Delivery)
                {
                    samples.Add((model.Body(offer.TargetBodyIndex).Orbit.SemiMajorAxis, offer.DeadlineSeconds));
                }
            }
        }

        samples.Sort((a, b) => a.Orbit.CompareTo(b.Orbit));
        int half = samples.Count / 2;
        double nearAverage = 0.0;
        double farAverage = 0.0;
        for (int i = 0; i < samples.Count; i++)
        {
            if (i < half)
            {
                nearAverage += samples[i].Deadline;
            }
            else
            {
                farAverage += samples[i].Deadline;
            }
        }

        nearAverage /= half;
        farAverage /= samples.Count - half;
        Assert.True(farAverage > nearAverage,
            $"Средний дедлайн дальней половины ({farAverage}) должен быть больше ближней ({nearAverage}).");
    }

    [Fact]
    public void GenerateOffers_SinglePlanetSystem_TargetsPlanetZero()
    {
        StarSystemModel single = V2TestKit.Model(SpectralClass.G, 1, hasStation: true, seed: 777UL);
        IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(0x1234UL, 0, 0, 0, 0, single);
        Assert.Equal(3, offers.Count);
        foreach (MissionOffer offer in offers)
        {
            Assert.Equal(0, offer.TargetBodyIndex);
            Assert.Equal(single.Body(0).Planet.Name, offer.TargetPlanetName);
        }
    }

    [Fact]
    public void GenerateOffers_NoPlanets_ReturnsEmpty_AndGenerateOfferThrows()
    {
        StarSystemModel empty = V2TestKit.Model(SpectralClass.G, 0, hasStation: false, seed: 42UL);
        Assert.Empty(MissionGenerator.GenerateOffers(1UL, 0, 0, 0, 0, empty));
        Assert.Throws<ArgumentException>(() => MissionGenerator.GenerateOffer(1UL, 0, 0, 0, 0, empty));
    }

    [Fact]
    public void GenerateOffers_InvalidArguments_Throw()
    {
        StarSystemModel model = StationModel(out _, out _);
        Assert.Throws<ArgumentNullException>(() => MissionGenerator.GenerateOffers(1UL, 0, 0, 0, 0, null!));
        Assert.Throws<ArgumentNullException>(() => MissionGenerator.GenerateOffer(1UL, 0, 0, 0, 0, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => MissionGenerator.GenerateOffers(1UL, -1, 0, 0, 0, model));
        Assert.Throws<ArgumentOutOfRangeException>(() => MissionGenerator.GenerateOffers(1UL, 0, -1, 0, 0, model));
        Assert.Throws<ArgumentOutOfRangeException>(() => MissionGenerator.GenerateOffers(1UL, 0, 0, -1, 0, model));
        Assert.Throws<ArgumentOutOfRangeException>(() => MissionGenerator.GenerateOffers(1UL, 0, 0, 0, -1, model));
        Assert.Throws<ArgumentOutOfRangeException>(() => MissionGenerator.GenerateOffer(1UL, 0, 0, 0, -1, model));
    }
}
