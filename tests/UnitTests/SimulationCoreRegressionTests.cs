using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии состояния ядра: административная постановка в док и прогресс разведки.
/// </summary>
public sealed class SimulationCoreRegressionTests
{
    /// <summary>
    /// Административная постановка в док посреди/после посадки не должна оставлять в снимке
    /// чужой <see cref="LandingPhase.Landed"/>: иначе следующая команда взлёта уводит корабль
    /// на старую площадку (телепорт к планете) вместо обычного полёта.
    /// </summary>
    [Fact]
    public void StartDockedAtStation_ClearsLandedSequence_SoTakeOffDoesNotTeleport()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        int body = FirstLandableBody(sim);
        M0TestKit.LandOnBody(sim, body);
        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        Assert.Equal(body, sim.DockedBodyIndex);

        Assert.True(sim.StartDockedAtStation());
        SimulationSnapshot docked = sim.CaptureSnapshot();
        Assert.True(docked.DockedStation);
        Assert.Equal(-1, docked.DockedBodyIndex);
        Assert.Equal(LandingPhase.None, docked.Landing.Phase);
        Assert.Equal(-1, docked.Landing.BodyIndex);

        // Взлёт с поверхности больше не запускается: корабль остаётся в доке, топливо не тратится.
        double fuelBefore = sim.Fuel;
        sim.Enqueue(new TakeOffCommand(1, 1));
        M0TestKit.Advance(sim, 240);
        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.True(after.DockedStation);
        Assert.Equal(LandingPhase.None, after.Landing.Phase);
        Assert.Equal(fuelBefore, after.Fuel, precision: 9);
        double dockDistance = sim.SystemModel.DistanceToStation(after.Position, after.SimTime);
        Assert.Equal(sim.SystemModel.StationDockRadius, dockDistance, precision: 12);
    }

    /// <summary>
    /// Контракт «Разведка» нельзя выполнить стоя в доке станции, даже если цель — планета-хозяин
    /// станции: прогресс сканирования идёт только в полёте/на поверхности цели, иначе квоту смены
    /// можно закрыть без полёта (3 с удержания + мгновенная сдача на станции).
    /// </summary>
    [Fact]
    public void Survey_DockedAtStation_DoesNotProgress_ButStillWorksInFlight()
    {
        WorldSimulation? sim = null;
        MissionOffer? survey = null;
        for (ulong seed = 1; seed <= 600 && survey is null; seed++)
        {
            var candidate = new WorldSimulation(seed);
            if (!candidate.SystemModel.HasStation || !candidate.StartDockedAtStation())
            {
                continue;
            }

            SimulationSnapshot board = candidate.CaptureSnapshot();
            foreach (MissionOffer candidateOffer in board.MissionOffers)
            {
                if (candidateOffer.Type != MissionType.Survey)
                {
                    continue;
                }

                double distance = candidate.SystemModel.DistanceToBody(candidateOffer.TargetBodyIndex, board.Position, board.SimTime);
                if (distance <= candidate.SurveyRadius(candidateOffer.TargetBodyIndex))
                {
                    survey = candidateOffer;
                    sim = candidate;
                    break;
                }
            }
        }

        Assert.NotNull(sim);
        Assert.NotNull(survey);
        WorldSimulation world = sim!;
        MissionOffer offer = survey!;

        double creditsBefore = world.Credits;
        world.Enqueue(new AcceptMissionCommand(1, 0, offer.OfferIndex));
        M0TestKit.Advance(world, 180); // 3 с — ровно время удержания в зоне сканирования

        SimulationSnapshot docked = world.CaptureSnapshot();
        Assert.True(docked.DockedStation);
        Assert.NotNull(docked.Mission);
        Assert.Equal(MissionStatus.Accepted, docked.Mission!.Status);
        Assert.Equal(0.0, docked.Mission.ProgressSeconds, precision: 9);
        Assert.Equal(creditsBefore, docked.Credits, precision: 9);
        Assert.DoesNotContain(docked.Notices, notice => notice.Code == "mission-completed");
        Assert.Equal(0, docked.Run.MissionsCompleted);

        // Полёт в зону цели по-прежнему снимает данные и даёт ReadyToReport.
        Vector3D bodyPosition = world.SystemModel.BodyPosition(offer.TargetBodyIndex, world.SimTime);
        Vector3D normal = (bodyPosition - world.CaptureSnapshot().Position).Normalized();
        Vector3D zone = bodyPosition + (normal * (11.0 * world.SystemModel.BodyRadius(offer.TargetBodyIndex)));
        world.InitializeShip(zone, Vector3D.Zero);
        M0TestKit.Advance(world, 181);

        SimulationSnapshot ready = world.CaptureSnapshot();
        Assert.False(ready.DockedStation);
        Assert.NotNull(ready.Mission);
        Assert.Equal(MissionStatus.ReadyToReport, ready.Mission!.Status);
        Assert.Equal(WorldSimulation.SurveyHoldSeconds, ready.Mission.ProgressSeconds, precision: 6);
        Assert.Equal(creditsBefore, ready.Credits, precision: 9);
    }

    private static int FirstLandableBody(WorldSimulation sim)
    {
        for (int i = 0; i < sim.SystemModel.BodyCount; i++)
        {
            if (sim.SystemModel.Body(i).Planet.Type != PlanetType.GasGiant)
            {
                return i;
            }
        }

        throw new Xunit.Sdk.XunitException("В системе нет планеты, пригодной для посадки.");
    }
}