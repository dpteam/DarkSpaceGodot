using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты заправки на станции: цена 3 кр./ед., ceil, отказы и уведомления.</summary>
public sealed class RefuelTests
{
    private static void BurnFuel(WorldSimulation sim, int cycles)
    {
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        int sequence = 0;
        for (int cycle = 0; cycle < cycles; cycle++)
        {
            sim.Enqueue(new MoveCommand(1, sequence++, 1.0, 0.0));
            for (int i = 0; i < 20; i++)
            {
                sim.Advance(0.25);
            }

            sim.Enqueue(new MoveCommand(1, sequence++, -1.0, 0.0));
            for (int i = 0; i < 20; i++)
            {
                sim.Advance(0.25);
            }
        }

        sim.Enqueue(new MoveCommand(1, sequence, 0.0, 0.0));
    }

    [Fact]
    public void Refuel_RequiresStation_ChargesCeilAndFillsTank()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        BurnFuel(sim, cycles: 1);
        double missing = sim.MaxFuel - sim.Fuel;
        Assert.True(missing > 0.5, "Топливо должно израсходоваться.");
        int expectedCost = (int)Math.Ceiling((missing * WorldSimulation.RefuelPricePerUnit) - 1e-9);
        Assert.True(expectedCost > 0);

        // Вне станции заправка отклоняется с уведомлением.
        double fuelBeforeDenied = sim.Fuel;
        sim.Enqueue(new RefuelCommand(1, 0));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(fuelBeforeDenied, sim.Fuel, precision: 12);
        SimulationNotice denied = sim.CaptureSnapshot().Notices[sim.CaptureSnapshot().Notices.Count - 1];
        Assert.Equal("refuel-denied", denied.Code);
        Assert.Contains("только на станции", denied.Text);

        M0TestKit.DockAtStation(sim);
        double creditsBefore = sim.Credits;
        sim.Enqueue(new RefuelCommand(1, 1));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot refueled = sim.CaptureSnapshot();
        Assert.Equal(sim.MaxFuel, refueled.Fuel, precision: 12);
        Assert.Equal(creditsBefore - expectedCost, refueled.Credits, precision: 6);
        Assert.Equal(expectedCost, refueled.Run.RefuelSpentCredits, precision: 9);
        SimulationNotice success = refueled.Notices[refueled.Notices.Count - 1];
        Assert.Equal("refuel", success.Code);
        Assert.Equal(NoticeKind.Success, success.Kind);
        Assert.Contains("Заправка: +", success.Text);
        Assert.Contains(" за " + expectedCost + " кр.", success.Text);
        Assert.Contains(" ед.", success.Text);

        // Повторная заправка при полном баке бесплатна и сообщает об этом.
        double creditsFull = refueled.Credits;
        sim.Enqueue(new RefuelCommand(1, 2));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot full = sim.CaptureSnapshot();
        Assert.Equal(creditsFull, full.Credits, precision: 6);
        Assert.Equal(sim.MaxFuel, full.Fuel, precision: 12);
        SimulationNotice fullNotice = full.Notices[full.Notices.Count - 1];
        Assert.Equal("refuel-full", fullNotice.Code);
        Assert.Contains("Бак полон", fullNotice.Text);
    }

    [Fact]
    public void Refuel_InsufficientCredits_DoesNotRefuel()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        BurnFuel(sim, cycles: 7);
        double missing = sim.MaxFuel - sim.Fuel;
        int cost = (int)Math.Ceiling((missing * WorldSimulation.RefuelPricePerUnit) - 1e-9);
        Assert.True(cost > 72, $"Ожидалась дорогая заправка, cost={cost}, missing={missing}");

        M0TestKit.DockAtStation(sim);
        int sequence = 0;
        for (int guard = 0; guard < 100 && sim.Credits >= cost; guard++)
        {
            sim.Enqueue(new BuyItemCommand(1, sequence++, 14, 1)); // «Рационы» — дешёвый предмет
            sim.Advance(M0TestKit.Dt);
        }

        Assert.True(sim.Credits < cost);
        double creditsBefore = sim.Credits;
        double fuelBefore = sim.Fuel;
        sim.Enqueue(new RefuelCommand(1, 100));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(fuelBefore, snapshot.Fuel, precision: 12);
        Assert.Equal(creditsBefore, snapshot.Credits, precision: 6);
        Assert.Equal(0.0, snapshot.Run.RefuelSpentCredits, precision: 12);
        SimulationNotice notice = snapshot.Notices[snapshot.Notices.Count - 1];
        Assert.Equal("refuel-credits", notice.Code);
        Assert.Contains("Не хватает кредитов на заправку", notice.Text);
    }

    [Fact]
    public void Refuel_AfterRunClosed_IsRejected()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        sim.Enqueue(new AbandonRunCommand(1, 0));
        sim.Advance(M0TestKit.Dt);
        sim.Enqueue(new RefuelCommand(1, 1));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(sim.MaxFuel, snapshot.Fuel, precision: 12);
        Assert.Equal(0.0, snapshot.Run.RefuelSpentCredits, precision: 12);
        SimulationNotice notice = snapshot.Notices[snapshot.Notices.Count - 1];
        Assert.Equal("refuel-denied", notice.Code);
        Assert.Contains("Смена закрыта", notice.Text);
    }
}
