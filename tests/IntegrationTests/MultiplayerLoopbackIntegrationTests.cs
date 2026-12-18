using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>
/// Интеграционные тесты мультиплеера поверх loopback-транспорта:
/// клиент → сервер → снимок состояния, а также детерминизм между инстансами сервера.
/// </summary>
public sealed class MultiplayerLoopbackIntegrationTests
{
    private const double Dt = 1.0 / 30.0;
    private const ulong WorldSeed = 0x4E455432303236UL; // "NET2O26"

    [Fact]
    public void ClientAndServer_ConvergeOverManyTicks()
    {
        var server = new GameServer(WorldSeed);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        // Сначала отворачиваем нос от станции (питч), чтобы не врезаться в неё на первом же импульсе тяги.
        client.Send(new RotateCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 15; i++)
        {
            server.Step(Dt);
        }

        client.Send(new MoveCommand(1, 1, 0.7, 0.2));
        for (int i = 0; i < 120; i++)
        {
            server.Step(Dt);
        }

        Assert.NotNull(client.Latest);
        Assert.Equal(server.CurrentSnapshot.Tick, client.Latest!.Tick);

        // Позиция, вычисленная сервером, доходит до клиента без искажений.
        Assert.Equal(server.CurrentSnapshot.Position, client.Latest.Position);
        Assert.True(client.Latest.Speed > 0, "После тяги вперёд в элитовской модели должна быть скорость.");
        Assert.False(client.Latest.Destroyed);
        Assert.True((client.Latest.Position - WorldSimulation.ShipSpawn).Length > 0);
    }

    [Fact]
    public void TwoServers_SameCommandScript_ProduceIdenticalSnapshots()
    {
        SimulationSnapshot a = RunServerScript();
        SimulationSnapshot b = RunServerScript();

        Assert.Equal(MessageCodec.EncodePayload(a), MessageCodec.EncodePayload(b));
    }

    [Fact]
    public void TwoPlayers_ReceiveSameAuthoritativeSnapshot()
    {
        var server = new GameServer(WorldSeed);

        LoopbackTransport.CreatePair(out LoopbackTransport c1t, out LoopbackTransport s1t);
        LoopbackTransport.CreatePair(out LoopbackTransport c2t, out LoopbackTransport s2t);
        var client1 = new GameClient(c1t);
        var client2 = new GameClient(c2t);
        server.AddConnection(1, s1t);
        server.AddConnection(2, s2t);

        client1.Send(new MoveCommand(1, 0, 1.0, 0.0));
        client2.Send(new ChatCommand(2, 0, "Лечу рядом."));
        server.Step(Dt);

        Assert.NotNull(client1.Latest);
        Assert.NotNull(client2.Latest);
        Assert.Equal(client1.Latest!.Position, client2.Latest!.Position);
        Assert.Contains("[2] Лечу рядом.", client1.Latest.ChatLog);
    }

    [Fact]
    public void Multiplayer_TradeIsAuthoritative()
    {
        var server = new GameServer(WorldSeed);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        client.Send(new BuyItemCommand(1, 0, 12, 4));
        server.Step(Dt);

        Assert.NotNull(client.Latest);
        Assert.Equal(4, client.Latest!.Cargo[12]);
        Assert.True(client.Latest.Credits < WorldSimulation.StartingCredits);
    }

    private static SimulationSnapshot RunServerScript()
    {
        var server = new GameServer(WorldSeed);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        server.AddConnection(1, serverTransport);

        clientTransport.Send(new NetworkMessage(NetMessageType.Command, 1, 0, CommandCodec.Encode(new MoveCommand(1, 0, 0.4, -0.2))));
        clientTransport.Send(new NetworkMessage(NetMessageType.Command, 1, 1, CommandCodec.Encode(new BuyItemCommand(1, 1, 12, 2))));
        for (int i = 0; i < 90; i++)
        {
            server.Step(Dt);
        }

        return server.CurrentSnapshot;
    }

    [Fact]
    public void Server_MissionCommandsAndGameplaySnapshot_RoundTripOverLoopback()
    {
        int stationSystemIndex = -1;
        StarSystemModel? stationModel = null;
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 0);
        for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
        {
            StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
            if (model.HasStation)
            {
                stationSystemIndex = systemIndex;
                stationModel = model;
                break;
            }
        }

        Assert.NotNull(stationModel);
        var server = new GameServer(WorldSeed);
        server.SetCurrentSystem(0, stationSystemIndex);
        server.InitializeShip(stationModel!.StationPosition(server.CurrentSnapshot.SimTime), Vector3D.Zero);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        client.Send(new DockStationCommand(1, 0));
        server.Step(Dt);
        Assert.NotNull(client.Latest);
        Assert.True(client.Latest!.DockedStation);
        Assert.Equal(3, client.Latest.MissionOffers.Count);
        Assert.Equal(WorldSimulation.TradeCargoCapacity, client.Latest.TradeCargoCapacity);
        Assert.Equal(RunStatus.Active, client.Latest.Run.Status);

        int offerIndex = client.Latest.MissionOffers[0].OfferIndex;
        client.Send(new AcceptMissionCommand(1, 1, offerIndex));
        client.Send(new RefuelCommand(1, 2));
        server.Step(Dt);
        Assert.NotNull(client.Latest.Mission);
        Assert.Equal(offerIndex, client.Latest.Mission!.Offer.OfferIndex);
        Assert.Equal(client.Latest.Mission.Offer.TargetBodyIndex, client.Latest.TargetBodyIndex);
        Assert.Contains(client.Latest.Notices, n => n.Code == "mission-accepted");
        Assert.Equal("refuel-full", client.Latest.Notices[client.Latest.Notices.Count - 1].Code);

        client.Send(new AbandonMissionCommand(1, 3));
        server.Step(Dt);
        Assert.Null(client.Latest.Mission);
        Assert.Equal(1, client.Latest.Run.MissionsFailed);
        Assert.Contains(client.Latest.Notices, n => n.Code == "mission-abandoned");

        client.Send(new NextRunCommand(1, 4));
        server.Step(Dt);
        Assert.Equal(RunStatus.Active, client.Latest.Run.Status);
        Assert.Contains(client.Latest.Notices, n => n.Code == "next-run-denied");

        client.Send(new AbandonRunCommand(1, 5));
        server.Step(Dt);
        Assert.Equal(RunStatus.Abandoned, client.Latest.Run.Status);
        client.Send(new NextRunCommand(1, 6));
        server.Step(Dt);
        Assert.Equal(RunStatus.Active, client.Latest.Run.Status);
        Assert.Equal(1, client.Latest.Run.RunIndex);
        Assert.Equal(WorldSimulation.StartingCredits, client.Latest.Credits, precision: 6);
        Assert.Null(client.Latest.Mission);
        Assert.Equal(3, client.Latest.MissionOffers.Count);
    }

    [Fact]
    public void Server_UndocksFromStation_AndDocksAgain()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 0);
        int stationSystemIndex = -1;
        StarSystemModel? stationModel = null;
        for (int systemIndex = 0; systemIndex < galaxy.StarCount && stationModel is null; systemIndex++)
        {
            StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
            if (model.HasStation)
            {
                stationSystemIndex = systemIndex;
                stationModel = model;
            }
        }

        Assert.NotNull(stationModel);
        var server = new GameServer(WorldSeed);
        server.SetCurrentSystem(0, stationSystemIndex);
        server.InitializeShip(stationModel!.StationPosition(server.CurrentSnapshot.SimTime), Vector3D.Zero);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        client.Send(new DockStationCommand(1, 0));
        server.Step(Dt);
        Assert.True(client.Latest!.DockedStation);

        // Старт из дока (посадка на корабль в хабе) идёт обычной командой через сетевой кодек.
        client.Send(new UndockStationCommand(1, 1));
        server.Step(Dt);
        Assert.NotNull(client.Latest);
        Assert.False(client.Latest!.DockedStation, "После отстыковки по сети корабль не должен считаться пристыкованным.");
        Assert.Contains(client.Latest.Notices, notice => notice.Code == "station-undocked");

        // Два отказа стыковки подряд не должны дублировать строку «Вы уже на станции».
        client.Send(new DockStationCommand(1, 2));
        server.Step(Dt);
        client.Send(new DockStationCommand(1, 3));
        server.Step(Dt);
        Assert.True(client.Latest!.DockedStation);
        Assert.Single(client.Latest.Notices, notice => notice.Code == "station-dock-denied");

        // И снова отстыковка доступна: состояние док-флагов не «залипает» между стартами.
        client.Send(new UndockStationCommand(1, 4));
        server.Step(Dt);
        Assert.False(client.Latest!.DockedStation);
    }

    [Fact]
    public void Server_HandlesTargetAndDockCommands()
    {
        var server = new GameServer(WorldSeed);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        client.Send(new SetTargetCommand(1, 0, 1));
        server.Step(Dt);
        Assert.Equal(1, client.Latest!.TargetBodyIndex);

        // Стыковка вдали от планеты не должна срабатывать.
        client.Send(new DockCommand(1, 1));
        server.Step(Dt);
        Assert.Equal(-1, client.Latest!.DockedBodyIndex);
    }

    [Fact]
    public void ThreeDimensionalFlight_IsSynchronized()
    {
        var server = new GameServer(WorldSeed);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        // Разворот по тангажу (нос уходит от станции) + тяга вперёд: корабль летит туда, куда смотрит.
        Vector3D initialPosition = server.CurrentSnapshot.Position;
        client.Send(new RotateCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 20; i++)
        {
            server.Step(Dt);
        }

        client.Send(new MoveCommand(1, 1, 1.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            server.Step(Dt);
        }

        Assert.NotNull(client.Latest);
        Assert.Equal(server.CurrentSnapshot.Position, client.Latest!.Position);
        Assert.True(client.Latest.Speed > 0, "После тяги вперёд должна быть скорость.");
        Assert.False(client.Latest.Destroyed);
        Assert.True((client.Latest.Position - initialPosition).Length > 0.001, "Корабль должен сместиться.");
        Assert.True((client.Latest.Position - WorldSimulation.ShipSpawn).Length > 0);
    }

    [Fact]
    public void ServerSimulation_ConservesEnergy_WithoutThrust()
    {
        // Без команд корабль движется только под гравитацией: удельная энергия должна сохраняться
        // (проверяем тот же закон, что и в ядре, но сквозь сетевой слой).
        var server = new GameServer(WorldSeed) { FlightMode = FlightMode.Newtonian };
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        server.AddConnection(1, serverTransport);

        double mu = server.GravitationalParameter;
        double Energy(SimulationSnapshot s) => Astro.SoftenedSpecificEnergy(mu, WorldSimulation.GravitySoftening, s.Position, s.Velocity);

        // V2: в Newtonian гравитация всех планет не консервативна в звёздной системе, а спавн у станции
        // падал бы на планету. Ставим корабль вдали от планет (20 AU над плоскостью эклиптики).
        server.InitializeShip(new DarkSpace.Core.Data.Vector3D(0.0, 0.0, 20.0), DarkSpace.Core.Data.Vector3D.Zero);

        // Придаём импульс один раз, затем обнуляем тягу и даём двигаться только под гравитацией звезды.
        clientTransport.Send(new NetworkMessage(NetMessageType.Command, 1, 0, CommandCodec.Encode(new MoveCommand(1, 0, 1.0, 0.2, 0.0))));
        server.Step(Dt);
        clientTransport.Send(new NetworkMessage(NetMessageType.Command, 1, 1, CommandCodec.Encode(new MoveCommand(1, 1, 0.0, 0.0, 0.0))));
        server.Step(Dt);
        Assert.False(server.CurrentSnapshot.Destroyed);
        double e0 = Energy(server.CurrentSnapshot);

        for (int i = 0; i < 2000; i++)
        {
            server.Step(Dt);
        }

        double e1 = Energy(server.CurrentSnapshot);
        Assert.True(Math.Abs((e1 - e0) / e0) < 0.01, $"Энергия через сеть должна сохраняться (e0={e0:0.000}, e1={e1:0.000}).");
    }
}
