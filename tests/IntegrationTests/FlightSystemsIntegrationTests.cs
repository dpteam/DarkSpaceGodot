using System.Linq;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>Интеграция систем полёта v7 (хаб-контракт, автонавигация) через авторитарный сервер и loopback.</summary>
public sealed class FlightSystemsIntegrationTests
{
    private const double Dt = 1.0 / 30.0;

    [Fact]
    public void Server_HubMissionAndAutoNavCommands_RoundTripOverLoopback()
    {
        ulong seed = 0;
        bool found = false;
        for (ulong candidate = 0; candidate < 512 && !found; candidate++)
        {
            StarSystemModel m0 = StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(candidate, 0), 0);
            if (m0.HasStation && MissionGenerator.GenerateOffers(candidate, 0, 0, 0, 0, m0).Count == 3)
            {
                seed = candidate;
                found = true;
            }
        }

        Assert.True(found, "Не найден мир со станцией и контрактами в системе 0.");
        StarSystemModel model = StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(seed, 0), 0);
        MissionOffer offer = MissionGenerator.GenerateOffers(seed, 0, 0, 0, 0, model)[0];

        var server = new GameServer(seed, runIndex: 0, initialMissionOfferIndex: offer.OfferIndex);
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        Assert.NotNull(client.Latest);
        Assert.Equal(offer.OfferIndex, client.Latest!.Mission?.Offer.OfferIndex);
        Assert.Equal(MissionStatus.Accepted, client.Latest.Mission!.Status);
        Assert.Equal(offer.TargetBodyIndex, client.Latest.TargetBodyIndex);
        Assert.False(client.Latest.AutoNav.Active);

        // Через сетевой кодек: цель — станция, автонавигация из спавна до зоны захвата.
        client.Send(new SetTargetCommand(1, 0, WorldSimulation.StationTargetIndex));
        client.Send(new SetAutoNavigateCommand(1, 1, true));
        for (int i = 0; i < 300 && (client.Latest is null || client.Latest.AutoNav.Phase != AutoNavPhase.Arrived); i++)
        {
            server.Step(Dt);
        }

        Assert.NotNull(client.Latest);
        Assert.Equal(AutoNavPhase.Arrived, client.Latest!.AutoNav.Phase);
        Assert.Equal(NavigationTargetKind.Station, client.Latest.AutoNav.TargetKind);
        Assert.True(client.Latest.AutoNav.DistanceAu <= model.StationCaptureRadius);
        Assert.Equal(FlightSpeedMode.Impulse, client.Latest.SpeedMode);
        Assert.Equal(MissionStatus.InTransit, client.Latest.Mission!.Status);

        client.Send(new DockStationCommand(1, 2));
        server.Step(Dt);
        Assert.NotNull(client.Latest);
        Assert.True(client.Latest!.DockedStation);
        Assert.Equal(offer.OfferIndex, client.Latest.Mission?.Offer.OfferIndex);

        // «Каскадёр» в доке запрещён и сообщает причину уведомлением.
        client.Send(new SetCascadeDriveCommand(1, 3, true));
        server.Step(Dt);
        Assert.NotNull(client.Latest);
        Assert.Equal(CascadeDrivePhase.Idle, client.Latest!.CascadeDrive.Phase);
        Assert.Equal("docked", client.Latest.CascadeDrive.Reason);
        Assert.Contains(client.Latest.Notices, n => n.Code == "cascade-denied");
    }
}
