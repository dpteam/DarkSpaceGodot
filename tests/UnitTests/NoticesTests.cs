using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты ленты уведомлений: монотонные Id, ёмкость, коды событий и культурная инвариантность.</summary>
public sealed class NoticesTests
{
    private static int CountCode(SimulationSnapshot snapshot, string code)
    {
        int count = 0;
        foreach (SimulationNotice notice in snapshot.Notices)
        {
            if (notice.Code == code)
            {
                count++;
            }
        }

        return count;
    }

    [Fact]
    public void Notices_IdsAreMonotonic_AndListIsCappedAtMaxNotices()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        Assert.Equal(1, sim.CaptureSnapshot().Notices[0].Id);

        // Одинаковые отказы больше не дублируются (их заменяет одна строка, см. UndockStationTests),
        // поэтому ленту наполняем разными событиями: отказ стыковки содержит дистанцию до станции,
        // и каждая попытка делается из новой детерминированной точки — буфер переполняется.
        for (int i = 0; i < 40; i++)
        {
            sim.InitializeShip(new Vector3D(0.0, 0.0, 20.0 + i), Vector3D.Zero);
            sim.Enqueue(new DockStationCommand(1, i));
            sim.Advance(M0TestKit.Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(WorldSimulation.MaxNotices, snapshot.Notices.Count);
        Assert.Equal(30, WorldSimulation.MaxNotices);
        long previousId = 0;
        foreach (SimulationNotice notice in snapshot.Notices)
        {
            Assert.True(notice.Id > previousId, "Id уведомлений должны строго возрастать.");
            previousId = notice.Id;
        }

        // В ленте остались только последние отказы: первый брифинг вытеснен лимитом.
        Assert.All(snapshot.Notices, n => Assert.Equal("station-dock-far", n.Code));
        Assert.True(snapshot.Notices[snapshot.Notices.Count - 1].Id > WorldSimulation.MaxNotices);
        Assert.DoesNotContain(snapshot.Notices, notice => notice.Id == 1);
    }

    [Fact]
    public void Notices_TextAndOffers_AreIndependentOfCurrentCulture()
    {
        SimulationSnapshot ru = RunCultureSensitiveScript("ru-RU");
        SimulationSnapshot en = RunCultureSensitiveScript("en-US");

        Assert.Equal(ru.Notices, en.Notices);
        Assert.Equal(ru.MissionOffers, en.MissionOffers);
        Assert.Equal(ru.Mission, en.Mission);
        Assert.Equal(SnapshotDigest.Compute(ru), SnapshotDigest.Compute(en));
        Assert.Equal(MessageCodec.EncodePayload(ru), MessageCodec.EncodePayload(en));

        // Убеждаемся, что в снимке действительно есть числа с плавающей точкой.
        Assert.Contains(ru.Notices, n => n.Code == "station-dock-far" && n.Text.Contains("а.е."));
        Assert.Contains(ru.Notices, n => n.Code == "trade-buy" && n.Text.Contains(" кр."));
    }

    private static SimulationSnapshot RunCultureSensitiveScript(string cultureName)
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        CultureInfo previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            WorldSimulation sim = M0TestKit.NewInStationSystem();
            sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
            sim.Enqueue(new DockStationCommand(1, 0));
            sim.Advance(M0TestKit.Dt);

            M0TestKit.DockAtStation(sim);
            int commodityId = 0;
            for (int id = 0; id < 17; id++)
            {
                if (sim.SystemModel.Market.Stock(id) > 0)
                {
                    commodityId = id;
                    break;
                }
            }

            sim.Enqueue(new BuyCommodityCommand(1, 1, commodityId, 1));
            sim.Advance(M0TestKit.Dt);
            sim.Enqueue(new AcceptMissionCommand(1, 2, sim.CaptureSnapshot().MissionOffers[0].OfferIndex));
            sim.Advance(M0TestKit.Dt);
            return sim.CaptureSnapshot();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void Notices_FuelLowAndFuelEmpty_FireOnce()
    {
        var profile = ShipPhysicsProfile.Default with { FuelMass = 0.1 };
        var sim = new WorldSimulation(0x51A7UL, profile);
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));
        M0TestKit.Advance(sim, 700);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(0.0, snapshot.Fuel, precision: 9);
        Assert.Equal(1, CountCode(snapshot, "fuel-low"));
        Assert.Equal(1, CountCode(snapshot, "fuel-empty"));
        SimulationNotice emptyNotice = snapshot.Notices[snapshot.Notices.Count - 1];
        Assert.Equal("fuel-empty", emptyNotice.Code);
        Assert.Equal(NoticeKind.Danger, emptyNotice.Kind);
        Assert.Contains("Топливо на нуле", emptyNotice.Text);
        SimulationNotice lowNotice = snapshot.Notices[snapshot.Notices.Count - 2];
        Assert.Equal("fuel-low", lowNotice.Code);
        Assert.Equal(NoticeKind.Warning, lowNotice.Kind);
        Assert.True(lowNotice.Id < emptyNotice.Id);
    }

    [Fact]
    public void Notices_DockFailures_HaveReasons()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new DockStationCommand(1, 0));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        SimulationNotice far = snapshot.Notices[snapshot.Notices.Count - 1];
        Assert.Equal("station-dock-far", far.Code);
        Assert.Equal(NoticeKind.Warning, far.Kind);
        Assert.Contains("до станции", far.Text);
        Assert.Contains("0.05", far.Text);
        Assert.False(snapshot.DockedStation);

        sim.Enqueue(new DockCommand(1, 1));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot noTarget = sim.CaptureSnapshot();
        SimulationNotice targetNotice = noTarget.Notices[noTarget.Notices.Count - 1];
        Assert.Equal("planet-dock-no-target", targetNotice.Code);
        Assert.Contains("выберите цель", targetNotice.Text);
    }

    [Fact]
    public void Notices_LandingAndTakeoff_AreReported()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        StarSystemModel model = sim.SystemModel;
        int bodyIndex = -1;
        for (int i = 0; i < model.BodyCount; i++)
        {
            if (model.Body(i).Planet.Type != PlanetType.GasGiant)
            {
                bodyIndex = i;
                break;
            }
        }

        Assert.True(bodyIndex >= 0);
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(
            sim,
            bodyIndex,
            clearance: 10.0 * model.BodyRadius(bodyIndex));
        V2TestKit.PlaceAt(sim, start, nose, 0.0);
        sim.Enqueue(new SetTargetCommand(1, 0, bodyIndex));
        sim.Enqueue(new DockCommand(1, 1));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(1, CountCode(sim.CaptureSnapshot(), "landing-started"));

        M0TestKit.Advance(sim, 479);
        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(1, CountCode(landed, "landed"));
        Assert.Contains(landed.Notices, n => n.Code == "landed" && n.Text.Contains("Посадка выполнена"));

        sim.Enqueue(new TakeOffCommand(1, 2));
        M0TestKit.Advance(sim, 1);
        Assert.Equal(1, CountCode(sim.CaptureSnapshot(), "takeoff-started"));
        M0TestKit.Advance(sim, 239);
        SimulationSnapshot orbit = sim.CaptureSnapshot();
        Assert.Equal(1, CountCode(orbit, "takeoff-complete"));
        Assert.Equal(LandingPhase.None, orbit.Landing.Phase);
    }
}
