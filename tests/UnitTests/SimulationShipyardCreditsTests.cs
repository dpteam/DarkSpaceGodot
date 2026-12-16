using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты аддитивного API кредитов верфи в доке (<see cref="WorldSimulation.TryAdjustShipyardCredits"/>
/// и <see cref="GameServer.TryAdjustShipyardCredits"/>): транзакции, отказ при нехватке,
/// неизменность формата снимка и golden-сценария.
/// </summary>
public sealed class SimulationShipyardCreditsTests
{
    private const ulong WorldSeed = 0x4F4459414C555441UL;

    [Fact]
    public void Simulation_AdjustsCreditsAndRejectsOverdraft()
    {
        var simulation = new WorldSimulation(WorldSeed, startingCredits: 100.0);

        Assert.Equal(100.0, simulation.Credits, 6);
        Assert.True(simulation.TryAdjustShipyardCredits(-40.0));
        Assert.Equal(60.0, simulation.Credits, 6);
        Assert.False(simulation.TryAdjustShipyardCredits(-100.0));
        Assert.Equal(60.0, simulation.Credits, 6);
        Assert.True(simulation.TryAdjustShipyardCredits(25.0));
        Assert.Equal(85.0, simulation.Credits, 6);
        Assert.False(simulation.TryAdjustShipyardCredits(double.NaN));
        Assert.Equal(85.0, simulation.Credits, 6);
    }

    [Fact]
    public void Simulation_DoesNotCountShipyardMoneyAsRunEarnings()
    {
        var simulation = new WorldSimulation(WorldSeed, startingCredits: 1000.0);

        Assert.True(simulation.TryAdjustShipyardCredits(-500.0));
        Assert.True(simulation.TryAdjustShipyardCredits(200.0));

        SimulationSnapshot snapshot = simulation.CaptureSnapshot();
        Assert.Equal(700.0, snapshot.Credits, 6);
        // Квота рейса не должна расти от продажи личного корабля.
        Assert.Equal(0.0, snapshot.Run.EarnedCredits, 6);
    }

    [Fact]
    public void Server_ExposesLiveCreditsAndAppliesDockedTransactions()
    {
        var server = new GameServer(WorldSeed, startingCredits: 500.0);

        Assert.Equal(500.0, server.Credits, 6);
        Assert.True(server.TryAdjustShipyardCredits(-200.0));
        Assert.Equal(300.0, server.Credits, 6);
        Assert.False(server.TryAdjustShipyardCredits(-301.0));
        Assert.Equal(300.0, server.Credits, 6);
        Assert.Equal(300.0, server.CurrentSnapshot.Credits, 6);
    }
}
