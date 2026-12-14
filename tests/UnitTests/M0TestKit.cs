using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие помощники тестов M0 «Смена»: поиск системы со станцией, стыковка, посадка, сдача контрактов.</summary>
internal static class M0TestKit
{
    public const double Dt = 1.0 / 60.0;
    private const ulong PreferredSeed = 0x571A7104UL;
    private static readonly object Gate = new();
    private static (ulong WorldSeed, int SystemIndex)? _cached;
    private static (ulong WorldSeed, int SystemIndex, int CommodityId)? _cheapCargoCached;

    /// <summary>Находит детерминированный мир/систему со станцией и всеми тремя типами контрактов на первой доске.</summary>
    public static (ulong WorldSeed, int SystemIndex) StationWorld()
    {
        lock (Gate)
        {
            if (_cached is { } cached)
            {
                return cached;
            }
        }

        for (ulong offset = 0; offset < 256; offset++)
        {
            ulong seed = offset == 0 ? PreferredSeed : 0x571A7104UL + offset;
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(seed, 0);
            for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
            {
                StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
                if (!model.HasStation || model.BodyCount == 0)
                {
                    continue;
                }

                IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 0, 0, model);
                bool hasDelivery = false;
                bool hasSurvey = false;
                bool hasSupply = false;
                foreach (MissionOffer offer in offers)
                {
                    hasDelivery |= offer.Type == MissionType.Delivery;
                    hasSurvey |= offer.Type == MissionType.Survey;
                    hasSupply |= offer.Type == MissionType.Supply;
                }

                if (hasDelivery && hasSurvey && hasSupply)
                {
                    lock (Gate)
                    {
                        _cached = (seed, systemIndex);
                    }

                    return (seed, systemIndex);
                }
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдены мир и система со станцией и всеми типами контрактов.");
    }

    /// <summary>
    /// Находит мир/систему со станцией, где можно купить 50 ед. одного товара на стартовые 1000 кр.
    /// </summary>
    public static (ulong WorldSeed, int SystemIndex, int CommodityId) CheapCargoStationWorld()
    {
        lock (Gate)
        {
            if (_cheapCargoCached is { } cached)
            {
                return cached;
            }
        }

        for (ulong offset = 0; offset < 512; offset++)
        {
            ulong seed = 0x571A7104UL + offset;
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(seed, 0);
            for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
            {
                StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
                if (!model.HasStation)
                {
                    continue;
                }

                for (int commodityId = 0; commodityId < 17; commodityId++)
                {
                    int price = model.Market.BuyPrice(commodityId);
                    if (model.Market.Stock(commodityId) >= 60
                        && (long)price * 60 <= WorldSimulation.StartingCredits)
                    {
                        var result = (seed, systemIndex, commodityId);
                        lock (Gate)
                        {
                            _cheapCargoCached = result;
                        }

                        return result;
                    }
                }
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдена станция с дешёвым товаром для теста лимита трюма.");
    }

    /// <summary>Создаёт симуляцию в системе с дешёвым товаром для теста лимита трюма.</summary>
    public static WorldSimulation NewInCheapCargoSystem(out int commodityId)
    {
        (ulong seed, int systemIndex, int foundCommodity) = CheapCargoStationWorld();
        commodityId = foundCommodity;
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        return sim;
    }

    /// <summary>Создаёт симуляцию в найденной системе со станцией (галактика 0).</summary>
    public static WorldSimulation NewInStationSystem(int runIndex = 0)
    {
        (ulong seed, int systemIndex) = StationWorld();
        var sim = new WorldSimulation(seed, runIndex: runIndex);
        sim.SetCurrentSystem(0, systemIndex);
        return sim;
    }

    public static void Advance(WorldSimulation sim, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            sim.Advance(Dt);
        }
    }

    /// <summary>Телепортирует корабль к станции и стыкуется (команда G).</summary>
    public static void DockAtStation(WorldSimulation sim, int playerId = 1)
    {
        Vector3D stationPosition = sim.SystemModel.StationPosition(sim.SimTime);
        sim.InitializeShip(stationPosition, Vector3D.Zero);
        sim.Enqueue(new DockStationCommand(playerId, sim.Tick));
        sim.Advance(Dt);
        Assert.True(sim.DockedStation, "Корабль должен состыковаться со станцией.");
    }

    /// <summary>Ставит корабль в коридор 40R планеты, начинает посадку (F) и ждёт 8 с до Landed.</summary>
    public static void LandOnBody(WorldSimulation sim, int bodyIndex, int playerId = 1)
    {
        StarSystemModel model = sim.SystemModel;
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(
            sim,
            bodyIndex,
            clearance: 10.0 * model.BodyRadius(bodyIndex));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new SetTargetCommand(playerId, sim.Tick, bodyIndex));
        sim.Enqueue(new DockCommand(playerId, sim.Tick + 1));
        Advance(sim, 480);
        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        Assert.Equal(bodyIndex, sim.DockedBodyIndex);
    }

    /// <summary>Купить товар для контракта «Снабжение» на рынке станции (корабль уже в доке).</summary>
    public static void BuySupplyCargo(WorldSimulation sim, MissionOffer offer, int playerId = 1)
    {
        Assert.True(sim.DockedStation);
        sim.Enqueue(new BuyCommodityCommand(playerId, sim.Tick, offer.CommodityId, offer.Quantity));
        sim.Advance(Dt);
        Assert.True(
            sim.CaptureSnapshot().TradeCargo.GetValueOrDefault(offer.CommodityId) >= offer.Quantity,
            "Товар для снабжения должен закупиться на станции.");
    }

    /// <summary>Принимает предложение (корабль уже на станции) и проверяет, что контракт стал активным.</summary>
    public static MissionState Accept(WorldSimulation sim, MissionOffer offer, int playerId = 1)
    {
        Assert.True(sim.DockedStation);
        Assert.Null(sim.ActiveMission);
        sim.Enqueue(new AcceptMissionCommand(playerId, sim.Tick, offer.OfferIndex));
        sim.Advance(Dt);
        MissionState? mission = sim.ActiveMission;
        Assert.NotNull(mission);
        Assert.Equal(offer.OfferIndex, mission!.Offer.OfferIndex);
        Assert.Equal(offer.TargetBodyIndex, sim.TargetBodyIndex);
        return mission;
    }

    /// <summary>Полный цикл сдачи контракта заданного типа (корабль уже на станции, контракт не активен).</summary>
    public static void CompleteOffer(WorldSimulation sim, MissionOffer offer, int playerId = 1)
    {
        Accept(sim, offer, playerId);
        if (offer.Type == MissionType.Supply)
        {
            BuySupplyCargo(sim, offer, playerId);
        }

        if (offer.Type == MissionType.Survey)
        {
            StarSystemModel model = sim.SystemModel;
            Vector3D bodyPosition = model.BodyPosition(offer.TargetBodyIndex, sim.SimTime);
            Vector3D normal = V2TestKit.PlanetNormalApproach(
                sim,
                offer.TargetBodyIndex,
                clearance: 10.0 * model.BodyRadius(offer.TargetBodyIndex)).Nose * -1.0;
            Vector3D start = bodyPosition + (normal * (11.0 * model.BodyRadius(offer.TargetBodyIndex)));
            sim.InitializeShip(start, Vector3D.Zero);
            Advance(sim, 181);
            MissionState? ready = sim.ActiveMission;
            Assert.NotNull(ready);
            Assert.Equal(MissionStatus.ReadyToReport, ready!.Status);
        }
        else
        {
            LandOnBody(sim, offer.TargetBodyIndex, playerId);
            MissionState? ready = sim.ActiveMission;
            Assert.NotNull(ready);
            Assert.Equal(MissionStatus.ReadyToReport, ready!.Status);
        }

        DockAtStation(sim, playerId);
        Assert.Null(sim.ActiveMission);
    }

    /// <summary>Индекс самого выгодного предложения на текущей доске (или -1).</summary>
    public static int BestOfferIndex(SimulationSnapshot snapshot)
    {
        int best = -1;
        int bestReward = int.MinValue;
        for (int i = 0; i < snapshot.MissionOffers.Count; i++)
        {
            MissionOffer offer = snapshot.MissionOffers[i];
            if (offer.RewardCredits > bestReward)
            {
                bestReward = offer.RewardCredits;
                best = i;
            }
        }

        return best;
    }

    public static void RunToQuota(WorldSimulation sim, int maxMissions = 10)
    {
        DockAtStation(sim);
        int guard = 0;
        while (sim.RunStatus == RunStatus.Active && guard++ < maxMissions)
        {
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            int best = BestOfferIndex(snapshot);
            Assert.True(best >= 0, "На доске должно быть предложение.");
            CompleteOffer(sim, snapshot.MissionOffers[best]);
        }

        Assert.Equal(RunStatus.QuotaMet, sim.RunStatus);
        Assert.True(sim.EarnedCredits >= WorldSimulation.RunQuotaCredits);
    }
}
