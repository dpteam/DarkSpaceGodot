using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой архитектуры перехода к бесшовному миру: политика переходов посадки/взлёта,
/// стриминг посадочного участка, мировой якорь посадочного участка (локальные метры ↔ AU)
/// и состояние присутствия на поверхности.
/// </summary>
public sealed class LandingArchitectureTests
{
    [Fact]
    public void LandingTransition_DescentIsOneContinuousSurfaceWorld_NoCurtainAtHandoff()
    {
        LandingTransitionFrame approach = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.10);
        Assert.Equal(LandingRenderMode.Orbital, approach.Mode);
        Assert.Equal(LandingStage.Approach, approach.Stage);
        Assert.False(approach.SurfaceVisible);
        Assert.True(approach.FlightWorldVisible);
        Assert.Equal(0.0, approach.HazeOpacity01, 12);
        Assert.Equal(0.0, approach.AtmosphereBlend01, 12);
        Assert.Equal(1.0, approach.SkySpaceBlend01, 12);
        Assert.True(approach.InputLocked);
        Assert.True(approach.Cancellable);

        // Перед стыком планета ещё в 3D-мире полёта; дымка цвета палитры проявляется к стыку.
        LandingTransitionFrame beforeHandoff = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.24);
        Assert.Equal(LandingRenderMode.Orbital, beforeHandoff.Mode);
        Assert.True(beforeHandoff.FlightWorldVisible);
        Assert.False(beforeHandoff.SurfaceVisible);
        Assert.InRange(beforeHandoff.HazeOpacity01, 0.01, LandingTransitionPolicy.MaxHazeOpacity - 1e-6);
        Assert.True(beforeHandoff.Cancellable);

        // Стык «полёт → 3D-площадка» на пике дымки, но дымка НЕ перекрывает экран (не шторка),
        // а небо в этот кадр ещё космическое — слои меняются без подмены картинки.
        LandingTransitionFrame handoff = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, LandingTransitionPolicy.DescentHandoffProgress);
        Assert.Equal(LandingRenderMode.Surface, handoff.Mode);
        Assert.Equal(LandingStage.Entry, handoff.Stage);
        Assert.True(handoff.SurfaceVisible);
        Assert.False(handoff.FlightWorldVisible);
        Assert.Equal(LandingTransitionPolicy.MaxHazeOpacity, handoff.HazeOpacity01, 12);
        Assert.False(handoff.OverlayOpaque);
        Assert.True(handoff.ShowsSurface3D);
        Assert.Equal(0.0, handoff.AtmosphereBlend01, 12);
        Assert.Equal(1.0, handoff.SkySpaceBlend01, 12);
        Assert.False(handoff.Cancellable);
        Assert.Equal(1.0, handoff.SurfaceCamera01, 12);

        // Сразу после стыка — та же 3D-площадка, дымка рассеивается, небо набирает атмосферу.
        LandingTransitionFrame afterHandoff = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.28);
        Assert.Equal(LandingRenderMode.Surface, afterHandoff.Mode);
        Assert.True(afterHandoff.SurfaceVisible);
        Assert.False(afterHandoff.OverlayOpaque);
        Assert.InRange(afterHandoff.HazeOpacity01, 0.01, LandingTransitionPolicy.MaxHazeOpacity - 1e-6);
        Assert.InRange(afterHandoff.SurfaceCamera01, 0.9, 0.999);
        Assert.InRange(afterHandoff.SkySpaceBlend01, 0.01, 0.99);

        // Середина снижения: дымка перехода уже сошла (не пустая шторка), камера опускается.
        LandingTransitionFrame midDescent = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.50);
        Assert.Equal(LandingRenderMode.Surface, midDescent.Mode);
        Assert.Equal(LandingStage.Descent, midDescent.Stage);
        Assert.Equal(0.0, midDescent.HazeOpacity01, 12);
        Assert.False(midDescent.OverlayOpaque);
        Assert.Equal(1.0, midDescent.AtmosphereBlend01, 12);
        Assert.Equal(0.0, midDescent.SkySpaceBlend01, 12);
        Assert.InRange(midDescent.SurfaceCamera01, 0.5, 0.8);

        // Касание: та же 3D-сцена, без затемнения и без смены картинки.
        LandingTransitionFrame touchdown = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.94);
        Assert.Equal(LandingRenderMode.Surface, touchdown.Mode);
        Assert.Equal(LandingStage.Touchdown, touchdown.Stage);
        Assert.True(touchdown.SurfaceVisible);
        Assert.Equal(0.0, touchdown.HazeOpacity01, 12);
        Assert.False(touchdown.OverlayOpaque);
        Assert.InRange(touchdown.SurfaceCamera01, 0.001, 0.2);
        Assert.Equal(1.0, touchdown.SunBlend01, 12);

        LandingTransitionFrame descentEnd = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 1.0);
        LandingTransitionFrame landed = LandingTransitionPolicy.Evaluate(LandingPhase.Landed, 1.0);
        LandingTransitionFrame takeoffStart = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.0);
        // Переход Descent → Landed → Takeoff не меняет ни картинку, ни камеру, ни дымку, ни свет.
        Assert.Equal(descentEnd.Mode, landed.Mode);
        Assert.Equal(descentEnd.SurfaceVisible, landed.SurfaceVisible);
        Assert.Equal(descentEnd.SurfaceCamera01, landed.SurfaceCamera01, 12);
        Assert.Equal(descentEnd.HazeOpacity01, landed.HazeOpacity01, 12);
        Assert.Equal(descentEnd.SkySpaceBlend01, landed.SkySpaceBlend01, 12);
        Assert.Equal(descentEnd.SunBlend01, landed.SunBlend01, 12);
        Assert.Equal(landed.SurfaceCamera01, takeoffStart.SurfaceCamera01, 12);
        Assert.Equal(landed.SunBlend01, takeoffStart.SunBlend01, 12);
        Assert.Equal(LandingRenderMode.Surface, takeoffStart.Mode);
        Assert.Equal(0.0, takeoffStart.SurfaceCamera01, 12);
        Assert.Equal(0.0, takeoffStart.HazeOpacity01, 12);
        Assert.Equal(1.0, takeoffStart.AtmosphereBlend01, 12);
        Assert.True(takeoffStart.SurfaceVisible);
        Assert.True(takeoffStart.InputLocked);
        Assert.False(takeoffStart.Cancellable);

        // Отмена возможна только в фазе Approach (до стыка/точки невозврата).
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.02).Cancellable);
        Assert.False(LandingTransitionPolicy.Evaluate(LandingPhase.Descent, LandingTransitionPolicy.DescentHandoffProgress).Cancellable);
    }

    [Fact]
    public void LandingTransition_SkyAndLightAreContinuousAcrossBothHandoffs()
    {
        // Небо не «прыгает» через стык: доля космоса непрерывна с обеих сторон (шаг сетки 1e-4).
        const double eps = 1e-4;
        foreach (double handoff in new[] { LandingTransitionPolicy.DescentHandoffProgress, LandingTransitionPolicy.TakeoffHandoffProgress })
        {
            LandingPhase phase = handoff < 0.5 ? LandingPhase.Descent : LandingPhase.Takeoff;
            double before = LandingTransitionPolicy.Evaluate(phase, handoff - eps).SkySpaceBlend01;
            double after = LandingTransitionPolicy.Evaluate(phase, handoff + eps).SkySpaceBlend01;
            Assert.True(Math.Abs(after - before) < 0.01, $"{phase}: небо скачет на стыке {handoff}: {before} → {after}");

            double hazeBefore = LandingTransitionPolicy.Evaluate(phase, handoff - eps).HazeOpacity01;
            double hazeAfter = LandingTransitionPolicy.Evaluate(phase, handoff + eps).HazeOpacity01;
            Assert.True(Math.Abs(hazeAfter - hazeBefore) < 0.01, $"{phase}: дымка скачет на стыке {handoff}");
        }

        // Дымка на стыке никогда не перекрывает мир: экран — атмосферная пелена, а не шторка.
        Assert.InRange(LandingTransitionPolicy.MaxHazeOpacity, 0.5, 0.95);
        for (int i = 0; i <= 4000; i++)
        {
            double p = i / 4000.0;
            foreach (LandingPhase phase in new[] { LandingPhase.Descent, LandingPhase.Takeoff })
            {
                LandingTransitionFrame frame = LandingTransitionPolicy.Evaluate(phase, p);
                Assert.False(frame.OverlayOpaque, $"{phase} p={p}: дымка перекрыла экран целиком");
                Assert.True(frame.ShowsSurface3D || frame.ShowsFlightWorld3D, $"{phase} p={p}: на экране нет 3D-мира");
            }
        }

        // Свет сцены полёта: солнце площадки держится весь заход/поверхность и плавно уходит
        // к свету звезды только после выхода на орбиту (а не кадром «щёлк»).
        Assert.Equal(1.0, LandingTransitionPolicy.Evaluate(LandingPhase.Landed, 1.0).SunBlend01, 12);
        Assert.Equal(1.0, LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.60).SunBlend01, 12);
        double half = LandingTransitionPolicy.Evaluate(
            LandingPhase.Takeoff,
            LandingTransitionPolicy.TakeoffHandoffProgress
                + ((LandingTransitionPolicy.TakeoffHazeEnd - LandingTransitionPolicy.TakeoffHandoffProgress) * 0.5)).SunBlend01;
        Assert.InRange(half, 0.05, 0.95);
        Assert.Equal(0.0, LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.80).SunBlend01, 12);
        Assert.Equal(0.0, LandingTransitionPolicy.Evaluate(LandingPhase.None, 0.0).SunBlend01, 12);

        // Сам переход света к свету звезды — чистый линейный шаг, а не мгновенная подмена.
        double blend = 1.0;
        double frameSeconds = 1.0 / 60.0;
        int frames = 0;
        while (blend > 0.0 && frames < 1000)
        {
            double next = LandingTransitionPolicy.Step(blend, 0.0, frameSeconds, LandingTransitionPolicy.SunBlendSeconds);
            Assert.True(next <= blend);
            Assert.True(blend - next <= (frameSeconds / LandingTransitionPolicy.SunBlendSeconds) + 1e-12);
            blend = next;
            frames++;
        }

        Assert.Equal(0.0, blend, 12);
        Assert.InRange(frames, 2, 240);
    }

    [Fact]
    public void LandingTransition_StepIsPureLinearApproach()
    {
        Assert.Equal(1.0, LandingTransitionPolicy.Step(0.0, 1.0, 10.0, 1.0));
        Assert.Equal(0.5, LandingTransitionPolicy.Step(0.0, 1.0, 0.5, 1.0), 12);
        Assert.Equal(0.75, LandingTransitionPolicy.Step(1.0, 0.0, 0.25, 1.0), 12);
        Assert.Equal(1.0, LandingTransitionPolicy.Step(1.0, 1.0, 0.25, 1.0), 12);
        // Нулевая/отрицательная длительность — сразу к цели; нечисловые шаг/длительность держат текущее
        // значение (сбой кадра не должен телепортировать свет).
        Assert.Equal(1.0, LandingTransitionPolicy.Step(0.0, 1.0, 0.016, 0.0));
        Assert.Equal(0.0, LandingTransitionPolicy.Step(double.NaN, 0.0, 0.016, 1.0), 12);
        Assert.Equal(0.5, LandingTransitionPolicy.Step(0.5, double.PositiveInfinity, 0.016, 1.0), 12);
        Assert.Equal(0.5, LandingTransitionPolicy.Step(0.5, 1.0, double.NaN, 1.0), 12);
        Assert.Equal(0.5, LandingTransitionPolicy.Step(0.5, 1.0, 0.016, double.NaN), 12);
        Assert.Equal(0.5, LandingTransitionPolicy.Step(0.5, 1.0, 0.016, double.PositiveInfinity), 12);
        // Отрицательный шаг не откатывает величину.
        Assert.Equal(0.25, LandingTransitionPolicy.Step(0.25, 1.0, -1.0, 1.0), 12);
    }

    [Fact]
    public void LandingStreaming_PrebuildsSurfaceBeforeItIsVisible()
    {
        // Участок обязан быть готов раньше первого кадра, где он виден на экране.
        Assert.True(LandingStreaming.SurfacePrebuildProgress < LandingTransitionPolicy.DescentHandoffProgress);
        Assert.Equal(0.0, LandingStreaming.SurfacePrebuildProgress, 12);
        Assert.True(LandingStreaming.ShouldPrebuildSurface(LandingPhase.Descent));
        Assert.True(LandingStreaming.ShouldPrebuildSurface(LandingPhase.Landed));
        Assert.True(LandingStreaming.ShouldPrebuildSurface(LandingPhase.Takeoff));
        Assert.False(LandingStreaming.ShouldPrebuildSurface(LandingPhase.None));
        Assert.True(LandingStreaming.IsSurfacePrebuildDue(LandingPhase.Descent, 0.0));
        Assert.False(LandingStreaming.IsSurfacePrebuildDue(LandingPhase.None, 0.5));
        Assert.False(LandingStreaming.IsSurfacePrebuildDue(LandingPhase.Descent, double.NaN));
    }

    [Fact]
    public void LandingTransition_TakeoffReturnsToFlightWorldUnderHaze()
    {
        LandingTransitionFrame start = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.0);
        Assert.Equal(LandingRenderMode.Surface, start.Mode);
        Assert.Equal(LandingStage.Liftoff, start.Stage);
        Assert.True(start.SurfaceVisible);
        Assert.True(start.ShowsSurface3D);
        Assert.False(start.FlightWorldVisible);
        Assert.Equal(0.0, start.HazeOpacity01, 12);

        // Отрыв: та же 3D-площадка, камера поднимается, шторки нет.
        LandingTransitionFrame liftoff = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.10);
        Assert.Equal(LandingRenderMode.Surface, liftoff.Mode);
        Assert.Equal(LandingStage.Liftoff, liftoff.Stage);
        Assert.True(liftoff.SurfaceVisible);
        Assert.Equal(0.0, liftoff.HazeOpacity01, 12);
        Assert.True(liftoff.SurfaceCamera01 > start.SurfaceCamera01);

        // Набор высоты: тот же 3D-мир, камера выше, дымка ещё не началась.
        LandingTransitionFrame ascent = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.32);
        Assert.Equal(LandingRenderMode.Surface, ascent.Mode);
        Assert.Equal(LandingStage.Ascent, ascent.Stage);
        Assert.Equal(0.0, ascent.HazeOpacity01, 12);
        Assert.True(ascent.SurfaceCamera01 > liftoff.SurfaceCamera01);

        // Перед стыком — дымка проявляется поверх 3D-площадки.
        LandingTransitionFrame beforeHandoff = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.61);
        Assert.Equal(LandingRenderMode.Surface, beforeHandoff.Mode);
        Assert.True(beforeHandoff.SurfaceVisible);
        Assert.InRange(beforeHandoff.HazeOpacity01, 0.01, LandingTransitionPolicy.MaxHazeOpacity - 1e-6);

        // Стык «3D-площадка → 3D-мир полёта» тоже на пике дымки (и не на глухой шторке), а небо
        // площадки к этому кадру уже космическое — обратная смена слоя так же незаметна.
        LandingTransitionFrame handoff = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, LandingTransitionPolicy.TakeoffHandoffProgress);
        Assert.Equal(LandingStage.Exit, handoff.Stage);
        Assert.False(handoff.SurfaceVisible);
        Assert.True(handoff.FlightWorldVisible);
        Assert.Equal(LandingTransitionPolicy.MaxHazeOpacity, handoff.HazeOpacity01, 12);
        Assert.False(handoff.OverlayOpaque);
        Assert.Equal(1.0, handoff.SurfaceCamera01, 12);
        Assert.Equal(0.0, handoff.AtmosphereBlend01, 12);
        Assert.Equal(1.0, handoff.SkySpaceBlend01, 12);
        Assert.Equal(1.0, handoff.SunBlend01, 12);

        LandingTransitionFrame orbitalReturn = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.66);
        Assert.Equal(LandingRenderMode.OrbitalReturn, orbitalReturn.Mode);
        Assert.Equal(LandingStage.Exit, orbitalReturn.Stage);
        Assert.False(orbitalReturn.OverlayOpaque);
        Assert.False(orbitalReturn.SurfaceVisible);
        Assert.True(orbitalReturn.FlightWorldVisible);
        Assert.InRange(orbitalReturn.HazeOpacity01, 0.01, LandingTransitionPolicy.MaxHazeOpacity - 1e-6);
        // Свет ещё не «щёлкнул» на звезду: он уходит плавно после выхода на орбиту.
        Assert.InRange(orbitalReturn.SunBlend01, 0.01, 0.99);

        LandingTransitionFrame orbital = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.80);
        Assert.Equal(LandingRenderMode.Orbital, orbital.Mode);
        Assert.True(orbital.FlightWorldVisible);
        Assert.Equal(0.0, orbital.HazeOpacity01, 12);
        Assert.Equal(0.0, orbital.SunBlend01, 12);

        LandingTransitionFrame finished = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 1.0);
        Assert.Equal(LandingRenderMode.Orbital, finished.Mode);
        Assert.Equal(0.0, finished.HazeOpacity01, 12);
        Assert.Equal(0.0, finished.AtmosphereBlend01, 12);
        Assert.Equal(1.0, finished.SkySpaceBlend01, 12);
        Assert.Equal(0.0, finished.SunBlend01, 12);
    }

    [Fact]
    public void LandingTransition_ExactlyOnePlanetWorld_StagesMonotonic_CameraMonotonic()
    {
        // Инвариант «нет двух планет одновременно» и монотонность стадий/камеры на сетке прогресса.
        LandingPhase[] phases = { LandingPhase.None, LandingPhase.Descent, LandingPhase.Landed, LandingPhase.Takeoff };
        foreach (LandingPhase phase in phases)
        {
            double previousCamera = double.NaN;
            double maxStage = double.MinValue;
            for (int i = 0; i <= 500; i++)
            {
                double p = i / 500.0;
                LandingTransitionFrame frame = LandingTransitionPolicy.Evaluate(phase, p);

                // Ровно один мир показывает планету; дымка никогда не перекрывает экран целиком, поэтому
                // 3D-мир виден в каждом кадре (шторки нет).
                Assert.True(frame.SurfaceVisible ^ frame.FlightWorldVisible);
                Assert.False(frame.ShowsSurface3D && frame.ShowsFlightWorld3D);
                Assert.True(frame.ShowsSurface3D || frame.ShowsFlightWorld3D);
                Assert.Equal(frame.Mode == LandingRenderMode.Surface, frame.SurfaceVisible);
                Assert.False(frame.OverlayOpaque);
                Assert.InRange(frame.HazeOpacity01, 0.0, LandingTransitionPolicy.MaxHazeOpacity);
                Assert.InRange(frame.SurfaceCamera01, 0.0, 1.0);
                Assert.InRange(frame.AtmosphereBlend01, 0.0, 1.0);
                Assert.Equal(1.0 - frame.AtmosphereBlend01, frame.SkySpaceBlend01, 12);
                Assert.InRange(frame.SunBlend01, 0.0, 1.0);

                double stage = (int)frame.Stage;
                if (phase is LandingPhase.Descent or LandingPhase.Takeoff)
                {
                    Assert.True(stage >= maxStage, $"{phase} стадия откатилась на p={p}: {frame.Stage}");
                    maxStage = stage;
                }

                if (phase == LandingPhase.Descent && frame.Stage is LandingStage.Entry or LandingStage.Descent or LandingStage.Touchdown)
                {
                    if (!double.IsNaN(previousCamera))
                    {
                        Assert.True(frame.SurfaceCamera01 <= previousCamera + 1e-12, $"Камера снижения поднялась на p={p}");
                    }

                    previousCamera = frame.SurfaceCamera01;
                }

                if (phase == LandingPhase.Takeoff && frame.SurfaceVisible)
                {
                    if (!double.IsNaN(previousCamera))
                    {
                        Assert.True(frame.SurfaceCamera01 >= previousCamera - 1e-12, $"Камера взлёта опустилась на p={p}");
                    }

                    previousCamera = frame.SurfaceCamera01;
                }
            }
        }

        // Дымка перехода — только в узких окнах у стыков (≤ 0.16 прогресса ≈ 1.3 с снижения).
        double descentHazeWindow = LandingTransitionPolicy.DescentHazeEnd - LandingTransitionPolicy.DescentHazeStart;
        double takeoffHazeWindow = LandingTransitionPolicy.TakeoffHazeEnd - LandingTransitionPolicy.TakeoffHazeStart;
        Assert.InRange(descentHazeWindow, 0.0, 0.16);
        Assert.InRange(takeoffHazeWindow, 0.0, 0.16);
        Assert.Equal(0.0, LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.45).HazeOpacity01, 12);
        Assert.Equal(0.0, LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.80).HazeOpacity01, 12);
        Assert.Equal(0.0, LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.30).HazeOpacity01, 12);
        Assert.Equal(0.0, LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.80).HazeOpacity01, 12);

        // Эталонные значения по фазам.
        LandingTransitionFrame landed = LandingTransitionPolicy.Evaluate(LandingPhase.Landed, 1.0);
        Assert.Equal(LandingRenderMode.Surface, landed.Mode);
        Assert.Equal(LandingStage.Landed, landed.Stage);
        Assert.True(landed.SurfaceVisible);
        Assert.False(landed.FlightWorldVisible);
        Assert.False(landed.OverlayOpaque);
        Assert.Equal(0.0, landed.HazeOpacity01, 12);
        Assert.Equal(0.0, landed.SurfaceCamera01, 12);
        Assert.Equal(1.0, landed.AtmosphereBlend01, 12);
        Assert.True(landed.InputLocked);
        Assert.False(landed.Cancellable);

        LandingTransitionFrame none = LandingTransitionPolicy.Evaluate(LandingPhase.None, 0.5);
        Assert.Equal(LandingRenderMode.Orbital, none.Mode);
        Assert.Equal(LandingStage.None, none.Stage);
        Assert.True(none.FlightWorldVisible);
        Assert.False(none.SurfaceVisible);
        Assert.False(none.OverlayOpaque);
        Assert.False(none.InputLocked);
        Assert.False(none.Cancellable);
        Assert.Equal(0.0, none.AtmosphereBlend01, 12);

        var snapshot = new LandingSnapshot(
            LandingPhase.Descent,
            0,
            0.4,
            60.0,
            0.2,
            1.0,
            2.0,
            30.0,
            LandingSiteKind.OpenGround,
            7UL,
            1.0);
        LandingTransitionFrame fromSnapshot = LandingTransitionPolicy.Evaluate(snapshot);
        Assert.Equal(LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.4), fromSnapshot);
        Assert.Equal(fromSnapshot.AtmosphereBlend01, LandingTransitionPolicy.AtmosphereBlend(LandingPhase.Descent, 0.4), 12);
        Assert.Equal(fromSnapshot.SurfaceCamera01, LandingTransitionPolicy.SurfaceCamera(LandingPhase.Descent, 0.4), 12);
    }

    [Fact]
    public void LandingCameraRig_StartsAtCockpit_AndRisesMonotonically()
    {
        LandingCameraPose cockpit = LandingCameraRig.Cockpit;
        Assert.Equal(cockpit, LandingCameraRig.ForSurfaceCamera(0.0));
        Assert.Equal(cockpit, LandingCameraRig.ForSurfaceCamera(-1.0));
        Assert.Equal(cockpit, LandingCameraRig.ForSurfaceCamera(double.NaN));
        Assert.Equal(0.0, LandingCameraRig.HeightMeters(0.0), 12);
        Assert.Equal(LandingCameraRig.HighAltitudeMeters, LandingCameraRig.HeightMeters(1.0), 9);
        Assert.Equal(LandingCameraRig.CockpitY, cockpit.Position.Y, 12);
        V2TestKit.Close(1.0, cockpit.Forward.Length, 1e-12);
        Assert.True(cockpit.Forward.Y < 0.0 && cockpit.Forward.Z < -0.9);

        double previousHeight = double.NegativeInfinity;
        double previousPitch = double.NegativeInfinity;
        double previousBack = double.NegativeInfinity;
        for (int i = 0; i <= 200; i++)
        {
            double c = i / 200.0;
            LandingCameraPose pose = LandingCameraRig.ForSurfaceCamera(c);
            V2TestKit.Close(1.0, pose.Forward.Length, 1e-12);
            Assert.True(double.IsFinite(pose.Fov) && pose.Fov >= LandingCameraRig.HighFov && pose.Fov <= LandingCameraRig.CockpitFov);
            double height = pose.Position.Y - LandingCameraRig.CockpitY;
            Assert.True(height >= previousHeight - 1e-12, $"Высота камеры не монотонна при c={c}");
            Assert.True(pose.Position.Z >= previousBack - 1e-12, $"Отход камеры назад не монотонен при c={c}");
            double pitchDegrees = Math.Atan2(-pose.Forward.Y, -pose.Forward.Z) * (180.0 / Math.PI);
            Assert.True(pitchDegrees >= previousPitch - 1e-9, $"Наклон камеры не монотонен при c={c}");
            previousHeight = height;
            previousPitch = pitchDegrees;
            previousBack = pose.Position.Z;
        }

        Assert.Equal(LandingCameraRig.ForSurfaceCamera(0.37), LandingCameraRig.ForSurfaceCamera(0.37));
    }

    [Fact]
    public void SurfaceAnchor_WorldRoundTripAndOrthonormalBasis()
    {
        Vector3D direction = new Vector3D(0.3, 0.4, 0.866).Normalized();
        var site = new LandingSite(12.5, -45.25, 90.0, direction, 0.12, 0x1234UL, LandingSiteKind.OpenGround);
        double radius = ScaleModelV2.EarthRadiusAu;
        var bodyPosition = new Vector3D(0.8, 0.1, -0.2);
        SurfaceAnchor anchor = SurfaceAnchor.Create(site, radius, bodyPosition, 3);

        Assert.Equal(3, anchor.BodyIndex);
        Assert.Equal(site, anchor.Site);
        Assert.Equal(0.12, anchor.SiteElevationKm, 12);
        V2TestKit.Close(1.0, anchor.UpDirection.Length, 1e-12);
        V2TestKit.Close(1.0, anchor.ForwardDirection.Length, 1e-12);
        V2TestKit.Close(1.0, anchor.RightDirection.Length, 1e-12);
        V2TestKit.Close(0.0, Vector3D.Dot(anchor.UpDirection, anchor.ForwardDirection), 1e-12);
        V2TestKit.Close(0.0, Vector3D.Dot(anchor.UpDirection, anchor.RightDirection), 1e-12);
        V2TestKit.Close(0.0, Vector3D.Dot(anchor.ForwardDirection, anchor.RightDirection), 1e-12);
        Vector3D cross = Vector3D.Cross(anchor.UpDirection, anchor.ForwardDirection);
        V2TestKit.Relative(1.0, Vector3D.Dot(cross, anchor.RightDirection), 1e-10);

        Vector3D expectedShip = bodyPosition + (anchor.UpDirection * (radius + site.ElevationAu));
        V2TestKit.Close(expectedShip.X, anchor.ShipWorldPositionAu.X, 1e-15);
        V2TestKit.Close(expectedShip.Y, anchor.ShipWorldPositionAu.Y, 1e-15);
        V2TestKit.Close(expectedShip.Z, anchor.ShipWorldPositionAu.Z, 1e-15);
        V2TestKit.Close(anchor.ShipWorldPositionAu.X, anchor.LocalPointToWorldAu(0.0, 0.0, 0.0).X, 1e-15);

        (double X, double Y, double Z)[] points =
        {
            (0.0, 0.0, 0.0),
            (3.5, 0.0, 0.9),
            (-12.25, 4.75, 18.5),
            (120.0, -2.5, -140.0),
        };
        foreach ((double x, double y, double z) in points)
        {
            Vector3D world = anchor.LocalPointToWorldAu(x, y, z);
            Vector3D localBack = anchor.WorldPointToLocalMeters(world);
            V2TestKit.Close(x, localBack.X, 1e-6);
            V2TestKit.Close(y, localBack.Y, 1e-6);
            V2TestKit.Close(z, localBack.Z, 1e-6);
            double distanceMeters = (world - anchor.SiteWorldPositionAu).Length * ScaleModelV2.AuKm;
            V2TestKit.Close(Math.Sqrt((x * x) + (y * y) + (z * z)), distanceMeters, 1e-5);
        }

        Vector3D hatchLocal = anchor.WorldPointToLocalMeters(anchor.HatchWorldPositionAu);
        V2TestKit.Close(SurfaceLayout.DefaultHatchX, hatchLocal.X, 1e-6);
        V2TestKit.Close(0.0, hatchLocal.Y, 1e-6);
        V2TestKit.Close(SurfaceLayout.DefaultHatchZ, hatchLocal.Z, 1e-6);
        Vector3D spawnLocal = anchor.WorldPointToLocalMeters(anchor.SpawnWorldPositionAu);
        V2TestKit.Close(SurfaceLayout.DefaultSpawnX, spawnLocal.X, 1e-6);
        V2TestKit.Close(SurfaceLayout.DefaultSpawnZ, spawnLocal.Z, 1e-6);

        SurfaceLayout layout = SurfaceLayoutGenerator.Create(1UL, PlanetType.Rocky, 1.0, 42UL, LandingSiteKind.OpenGround);
        SurfacePointOfInterest poi = layout.Points[0];
        Vector3D poiWorld = anchor.PoiWorldPositionAu(poi);
        Vector3D poiLocal = anchor.WorldPointToLocalMeters(poiWorld);
        V2TestKit.Close(poi.X, poiLocal.X, 1e-5);
        V2TestKit.Close(poi.HeightMeters, poiLocal.Y, 1e-5);
        V2TestKit.Close(poi.Z, poiLocal.Z, 1e-5);

        SurfaceAnchor second = SurfaceAnchor.Create(site, radius, bodyPosition, 3);
        Assert.Equal(anchor.SiteWorldPositionAu, second.SiteWorldPositionAu);
        Assert.Equal(anchor.UpDirection, second.UpDirection);
        Assert.Equal(anchor.ForwardDirection, second.ForwardDirection);
        Assert.Equal(anchor.RightDirection, second.RightDirection);
    }

    [Fact]
    public void SurfaceAnchor_CreateFromLandingSnapshotResolvesSite()
    {
        var planet = new PlanetData(
            "P",
            PlanetType.Oceanic,
            1.0,
            "a",
            12.0,
            false,
            false,
            false,
            Array.Empty<string>(),
            "d",
            0x5EED1234UL);
        var body = new SystemBody(
            0,
            new OrbitData(0, 1.0, 0.05, 0.0, 0.0, 0.0, 0.0, 600.0, 1UL),
            planet,
            ScaleModelV2.PlanetRadiusAu(PlanetType.Oceanic));
        Vector3D approach = new Vector3D(0.3, -0.5, 0.8).Normalized();
        LandingSite site = LandingSiteGenerator.Resolve(body, approach);
        var landing = new LandingSnapshot(
            LandingPhase.Landed,
            0,
            1.0,
            0.0,
            0.0,
            site.LatitudeDeg,
            site.LongitudeDeg,
            site.HeadingDeg,
            site.Kind,
            site.Seed,
            planet.Gravity);
        var bodyPosition = new Vector3D(0.5, -0.2, 0.9);
        SurfaceAnchor anchor = SurfaceAnchor.Create(0, body, bodyPosition, landing);

        Assert.Equal(site.Seed, anchor.Site.Seed);
        Assert.Equal(site.LatitudeDeg, anchor.Site.LatitudeDeg, 12);
        Assert.Equal(site.LongitudeDeg, anchor.Site.LongitudeDeg, 12);
        Assert.Equal(site.HeadingDeg, anchor.Site.HeadingDeg, 12);
        Assert.Equal(site.ElevationKm, anchor.Site.ElevationKm, 12);
        V3Close(site.Direction, anchor.UpDirection, 1e-9);
        Vector3D expectedDirection = SurfaceAnchor.DirectionFromDegrees(site.LatitudeDeg, site.LongitudeDeg);
        V3Close(expectedDirection, anchor.UpDirection, 1e-9);
        V2TestKit.Close(1.0, SurfaceAnchor.DirectionFromDegrees(90.0, 0.0).Length, 1e-12);
        V2TestKit.Close(0.0, SurfaceAnchor.DirectionFromDegrees(0.0, 0.0).Y, 1e-12);
    }

    [Fact]
    public void SurfacePresence_EnterExitLookJumpAndInteractions()
    {
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(41UL, PlanetType.Rocky, 1.0, 17UL, LandingSiteKind.OpenGround);
        var presence = new SurfacePresence();
        Assert.Equal(SurfacePresenceMode.Cockpit, presence.Mode);
        Assert.False(presence.IsWalking);
        Assert.Null(presence.FindCandidate(layout));
        Assert.False(presence.ExitWalk());
        Assert.False(presence.QueueJump());

        Assert.True(presence.EnterWalk(layout));
        Assert.True(presence.IsWalking);
        Assert.Equal(SurfacePresenceMode.Walking, presence.Mode);
        Assert.False(presence.EnterWalk(layout));
        Assert.Equal(layout.SpawnX, presence.Walker.X, 12);
        Assert.Equal(layout.SpawnZ, presence.Walker.Z, 12);
        Assert.Equal(layout.SpawnYawRadians, presence.CameraYaw, 12);
        Assert.Equal(SurfacePresence.DefaultCameraPitchRadians, presence.CameraPitch, 12);

        presence.ApplyLook(0.5, 0.25);
        Assert.Equal(layout.SpawnYawRadians + 0.5, presence.CameraYaw, 12);
        Assert.Equal(SurfacePresence.DefaultCameraPitchRadians + 0.25, presence.CameraPitch, 12);
        presence.ApplyLook(0.0, 100.0);
        Assert.Equal(SurfacePresence.MaxCameraPitchRadians, presence.CameraPitch, 12);
        presence.ApplyLook(0.0, -100.0);
        Assert.Equal(SurfacePresence.MinCameraPitchRadians, presence.CameraPitch, 12);

        // Прыжок из очереди: первый шаг отрывает от земли, очередь сбрасывается.
        Assert.True(presence.QueueJump());
        Assert.True(presence.JumpQueued);
        var idle = new SurfaceWalkInput(0.0, 0.0, presence.CameraYaw, Sprint: false, JumpPressed: false);
        presence.Step(layout, idle, 1.0 / 60.0);
        Assert.False(presence.JumpQueued);
        Assert.False(presence.Walker.Grounded);
        Assert.True(presence.Walker.VelocityY > 0.0);

        // У люка доступен корабль; взаимодействие возвращает в кокпит.
        SurfaceInteractTarget? shipTarget = presence.FindCandidate(layout);
        Assert.NotNull(shipTarget);
        Assert.Equal(SurfaceInteractKind.Ship, shipTarget!.Value.Kind);
        SurfaceInteractResult enterShip = presence.Interact(layout, shipTarget.Value);
        Assert.True(enterShip.EnterShip);
        Assert.False(presence.IsWalking);
        Assert.Equal(SurfacePresenceMode.Cockpit, presence.Mode);
        Assert.Null(presence.FindCandidate(layout));

        // Снова выходим, идём к кристаллу, собираем его.
        Assert.True(presence.EnterWalk(layout));
        SurfacePointOfInterest crystal = default;
        for (int i = 0; i < layout.Points.Count; i++)
        {
            if (layout.Points[i].Kind == SurfacePoiKind.Crystal)
            {
                crystal = layout.Points[i];
                break;
            }
        }

        presence.Walker.Reset(layout, crystal.X + 1.0, crystal.Z);
        SurfaceInteractTarget? poiTarget = presence.FindCandidate(layout);
        Assert.NotNull(poiTarget);
        Assert.Equal(crystal.Id, poiTarget!.Value.Id);
        SurfaceInteractResult collected = presence.Interact(layout, poiTarget.Value);
        Assert.True(collected.CollectedNow);
        Assert.Equal(1, presence.Exploration.CollectedCount);
        Assert.Null(presence.FindCandidate(layout));
        presence.ResetExploration();
        Assert.Equal(0, presence.Exploration.CollectedCount);
        Assert.NotNull(presence.FindCandidate(layout));

        Assert.True(presence.ExitWalk());
        Assert.False(presence.IsWalking);
        Assert.False(presence.ExitWalk());
    }

    private static void V3Close(Vector3D expected, Vector3D actual, double tolerance)
    {
        V2TestKit.Close(expected.X, actual.X, tolerance);
        V2TestKit.Close(expected.Y, actual.Y, tolerance);
        V2TestKit.Close(expected.Z, actual.Z, tolerance);
    }
}
