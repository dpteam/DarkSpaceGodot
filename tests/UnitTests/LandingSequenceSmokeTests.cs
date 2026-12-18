using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// «Headless»-прогон полной последовательности посадки и взлёта через настоящее ядро
/// (<see cref="WorldSimulation"/>: заход → 8 с снижения → касание → 4 с взлёта → орбита) с проверкой
/// бесшовности кадра перехода в каждом тике: нет непрозрачной дымки/шторки, всегда ровно один
/// 3D-мир, небо и камера меняются непрерывно, свет уходит к звезде плавно, а участок построен
/// раньше, чем стал виден. Движок не запускается — проверяется чистая логика перехода.
/// </summary>
public sealed class LandingSequenceSmokeTests
{
    private static readonly ulong LandingWorldSeed = V2TestKit.FindWorldSeed(
        type => type != PlanetType.GasGiant && type != PlanetType.Ice,
        requireStation: true);

    [Fact]
    public void FullDescentAndTakeoff_TransitionStaysSeamlessEveryTick()
    {
        var sim = new WorldSimulation(LandingWorldSeed);
        StarSystemModel model = sim.SystemModel;
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 10.0 * model.BodyRadius(0));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.Enqueue(new DockCommand(1, 1));

        // Заход и снижение: 8 с при 60 Гц.
        LandingTransitionFrame previous = LandingTransitionPolicy.Evaluate(sim.CaptureSnapshot().Landing);
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        Assert.Equal(1.0, previous.SkySpaceBlend01, 12);
        Assert.True(LandingStreaming.IsSurfacePrebuildDue(sim.LandingPhase, 0.0) == false,
            "Вне захода участок строить не нужно.");

        bool prebuildSeen = false;
        for (int tick = 0; tick < 480; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
            LandingSnapshot landing = sim.CaptureSnapshot().Landing;
            LandingTransitionFrame frame = LandingTransitionPolicy.Evaluate(landing);

            Assert.False(frame.OverlayOpaque, $"Дымка перекрыла экран на тике {tick} (p={landing.Progress:0.000})");
            Assert.True(frame.SurfaceVisible ^ frame.FlightWorldVisible,
                $"На тике {tick} планету показывает не ровно один мир");
            // Небо и дымка меняются по кадру плавно: за 1/60 с доля уходит не больше чем на 6 % (это предел
            // крутизны smoothstep в окнах перехода, а не скачок).
            Assert.True(Math.Abs(frame.SkySpaceBlend01 - previous.SkySpaceBlend01) <= 0.06,
                $"Небо скачет на тике {tick}: {previous.SkySpaceBlend01:0.000} → {frame.SkySpaceBlend01:0.000}");
            Assert.True(Math.Abs(frame.HazeOpacity01 - previous.HazeOpacity01) <= 0.06,
                $"Дымка скачет на тике {tick}");
            // Камера посадки непрерывна: высота меняется не больше чем на 1 % доли за тик (сравнение
            // имеет смысл только когда сцена площадки реально в кадре — вне её поза не применяется).
            if (previous.SurfaceVisible || frame.SurfaceVisible)
            {
                Assert.True(Math.Abs(frame.SurfaceCamera01 - previous.SurfaceCamera01) <= 0.01,
                    $"Посадочная камера прыгнула на тике {tick}");
            }
            if (LandingStreaming.IsSurfacePrebuildDue(landing.Phase, landing.Progress))
            {
                prebuildSeen = true;
            }

            if (landing.Phase == LandingPhase.Descent)
            {
                // Участок обязан быть предсобран с первого кадра захода — до первого видимого кадра.
                Assert.True(prebuildSeen);
                if (frame.SurfaceVisible)
                {
                    Assert.True(prebuildSeen, "Сцена участка видна до предсборки.");
                }
            }

            previous = frame;
        }

        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        LandingTransitionFrame landed = LandingTransitionPolicy.Evaluate(sim.CaptureSnapshot().Landing);
        Assert.True(landed.SurfaceVisible);
        Assert.Equal(1.0, landed.AtmosphereBlend01, 12);
        Assert.Equal(0.0, landed.SkySpaceBlend01, 12);
        Assert.Equal(1.0, landed.SunBlend01, 12);

        // Взлёт: 4 с при 60 Гц + кадры на плавный возврат света к звезде.
        sim.Enqueue(new TakeOffCommand(1, 100));
        double lightBlend = 1.0;
        bool sawTakeoffHandoff = false;
        bool sawPartialLight = false;
        for (int tick = 0; tick < 240; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
            LandingSnapshot landing = sim.CaptureSnapshot().Landing;
            LandingTransitionFrame frame = LandingTransitionPolicy.Evaluate(landing);
            lightBlend = LandingTransitionPolicy.Step(lightBlend, frame.SunBlend01, V2TestKit.Dt60, LandingTransitionPolicy.SunBlendSeconds);
            sawPartialLight |= lightBlend > 0.05 && lightBlend < 0.95;

            Assert.False(frame.OverlayOpaque);
            Assert.True(frame.SurfaceVisible ^ frame.FlightWorldVisible);
            Assert.True(Math.Abs(frame.SkySpaceBlend01 - previous.SkySpaceBlend01) <= 0.06,
                $"Небо скачет на взлёте, тик {tick}");
            if (!frame.SurfaceVisible && landing.Phase == LandingPhase.Takeoff)
            {
                sawTakeoffHandoff = true;
            }

            previous = frame;
        }

        Assert.True(sawTakeoffHandoff, "Взлёт должен вернуть 3D-мир полёта.");
        Assert.Equal(LandingPhase.None, sim.LandingPhase);

        // Свет не «щёлкнул» в один кадр: он прошёл через промежуточные значения и к орбите
        // плавно дошёл до света звезды.
        Assert.True(sawPartialLight, "Свет должен уходить к звезде плавно, а не одним кадром.");
        LandingTransitionFrame orbital = LandingTransitionPolicy.Evaluate(sim.CaptureSnapshot().Landing);
        Assert.Equal(0.0, orbital.SunBlend01, 12);
        Assert.Equal(0.0, lightBlend, 12);
    }

    [Fact]
    public void DescentAndTakeoff_AreDeterministic_HeadlessReplay()
    {
        (LandingTransitionFrame[] descent, LandingTransitionFrame[] takeoff) First(ulong seed)
        {
            var sim = new WorldSimulation(seed);
            StarSystemModel model = sim.SystemModel;
            (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 10.0 * model.BodyRadius(0));
            V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
            sim.Enqueue(new SetTargetCommand(1, 0, 0));
            sim.Enqueue(new DockCommand(1, 1));
            var descent = new LandingTransitionFrame[480];
            for (int tick = 0; tick < descent.Length; tick++)
            {
                sim.Advance(V2TestKit.Dt60);
                descent[tick] = LandingTransitionPolicy.Evaluate(sim.CaptureSnapshot().Landing);
            }

            sim.Enqueue(new TakeOffCommand(1, 100));
            var takeoff = new LandingTransitionFrame[240];
            for (int tick = 0; tick < takeoff.Length; tick++)
            {
                sim.Advance(V2TestKit.Dt60);
                takeoff[tick] = LandingTransitionPolicy.Evaluate(sim.CaptureSnapshot().Landing);
            }

            return (descent, takeoff);
        }

        (LandingTransitionFrame[] a, LandingTransitionFrame[] b) = First(LandingWorldSeed);
        (LandingTransitionFrame[] c, LandingTransitionFrame[] d) = First(LandingWorldSeed);
        Assert.Equal(a, c);
        Assert.Equal(b, d);
    }
}