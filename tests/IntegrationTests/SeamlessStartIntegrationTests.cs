using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Start;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>
/// Headless-старт бесшовной смены через авторитарный сервер и loopback: тик 0 приходит клиенту
/// уже в доке станции (3D-хаб открывается поверх того же мира), а тяга вперёд снимает корабль
/// с дока без смены сцены, без карточки «СМЕНА НАЧАЛАСЬ» и без шторки.
/// </summary>
public sealed class SeamlessStartIntegrationTests
{
    private const double Dt = 1.0 / 60.0;
    private const ulong Seed = 0x571A7104UL;

    [Fact]
    public void Server_SeamlessStart_DocksAtTickZeroAndUndocksByThrust()
    {
        RunStartPlan plan = RunStartPlan.Seamless(Seed);
        Assert.True(plan.IsSeamless);

        var server = new GameServer(Seed);
        server.SetCurrentSystem(0, plan.SystemIndex);
        Assert.True(server.StartDockedAtStation(), "В стартовой системе должна быть станция.");

        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);

        Assert.NotNull(client.Latest);
        SimulationSnapshot start = client.Latest!;
        Assert.True(start.DockedStation, "Клиент должен получить тик 0 уже в доке станции.");
        Assert.Equal(plan.StationName, start.StationName);
        Assert.Equal(DarkSpace.Core.Simulation.Run.RunStatus.Active, start.Run.Status);
        Assert.Equal(0.0, start.Speed, precision: 12);

        // Кабина: тяга вперёд — реальный отход от станции, мир и смена продолжаются.
        client.Send(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        server.Step(Dt);

        Assert.NotNull(client.Latest);
        SimulationSnapshot after = client.Latest!;
        Assert.False(after.DockedStation, "Тяга вперёд снимает корабль с дока.");
        Assert.True(after.Speed > 0.0);
        Assert.Equal(DarkSpace.Core.Simulation.Run.RunStatus.Active, after.Run.Status);
        Assert.True(
            after.Run.TimeRemainingSeconds <= start.Run.TimeRemainingSeconds,
            "Таймер смены идёт без остановки на переходе станция → космос.");
    }
}
