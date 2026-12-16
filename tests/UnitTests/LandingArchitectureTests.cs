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
/// мировой якорь посадочного участка (локальные метры ↔ AU) и состояние присутствия на поверхности.
/// </summary>
public sealed class LandingArchitectureTests
{
    [Fact]
    public void LandingTransition_DescentModesAndWeightsFollowPolicy()
    {
        LandingTransitionFrame approach = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.10);
        Assert.Equal(LandingRenderMode.Orbital, approach.Mode);
        Assert.Equal(LandingStage.Approach, approach.Stage);
        Assert.False(approach.OverlayOpaque);
        Assert.False(approach.DescentShaderVisible);
        Assert.False(approach.TerrainShaderVisible);
        Assert.False(approach.SurfaceVisible);
        Assert.True(approach.FlightWorldVisible);
        Assert.Equal(0.0, approach.ShaderProgress01, 12);
        Assert.Equal(0.0, approach.CurtainOpacity01, 12);
        Assert.Equal(0.0, approach.AtmosphereBlend01, 12);
        Assert.True(approach.InputLocked);
        Assert.True(approach.Cancellable);

        LandingTransitionFrame curtainIn = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.24);
        Assert.Equal(LandingRenderMode.Orbital, curtainIn.Mode);
        Assert.False(curtainIn.OverlayOpaque);
        Assert.True(curtainIn.FlightWorldVisible);
        Assert.InRange(curtainIn.CurtainOpacity01, 0.01, 0.99);
        Assert.True(curtainIn.Cancellable);

        LandingTransitionFrame shaderIn = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.27);
        Assert.Equal(LandingRenderMode.DescentOverlay, shaderIn.Mode);
        Assert.Equal(LandingStage.Entry, shaderIn.Stage);
        Assert.True(shaderIn.OverlayOpaque);
        Assert.True(shaderIn.DescentShaderVisible);
        Assert.False(shaderIn.TerrainShaderVisible);
        Assert.False(shaderIn.FlightWorldVisible);
        Assert.Equal(1.0, shaderIn.CurtainOpacity01, 12);
        Assert.Equal((0.27 - 0.25) / 0.75, shaderIn.ShaderProgress01, 12);
        Assert.InRange(shaderIn.AtmosphereBlend01, 0.001, 0.999);
        Assert.False(shaderIn.Cancellable);

        LandingTransitionFrame midDescent = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.50);
        Assert.Equal(LandingRenderMode.DescentOverlay, midDescent.Mode);
        Assert.Equal(LandingStage.Descent, midDescent.Stage);
        Assert.Equal(0.0, midDescent.CurtainOpacity01, 12);
        Assert.Equal((0.50 - 0.25) / 0.75, midDescent.ShaderProgress01, 12);
        Assert.Equal(1.0, midDescent.AtmosphereBlend01, 12);

        LandingTransitionFrame terrainIn = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.94);
        Assert.Equal(LandingRenderMode.TerrainOverlay, terrainIn.Mode);
        Assert.Equal(LandingStage.Touchdown, terrainIn.Stage);
        Assert.True(terrainIn.TerrainShaderVisible);
        Assert.False(terrainIn.DescentShaderVisible);
        Assert.True(terrainIn.OverlayOpaque);
        Assert.InRange(terrainIn.CurtainOpacity01, 0.01, 0.99);
        Assert.Equal(0.0, terrainIn.ShaderProgress01, 12);

        // После проявления пейзаж касания затемняется шторкой к Landed: 2D-пейзаж не
        // сменяется 3D-поверхностью встык (в конце снижения экран уже тёмный).
        LandingTransitionFrame terrainHold = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.97);
        Assert.Equal(LandingRenderMode.TerrainOverlay, terrainHold.Mode);
        Assert.True(terrainHold.TerrainShaderVisible);
        Assert.Equal(0.0, terrainHold.CurtainOpacity01, 12);

        LandingTransitionFrame terrainFadeOut = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.98);
        Assert.Equal(LandingRenderMode.TerrainOverlay, terrainFadeOut.Mode);
        Assert.True(terrainFadeOut.TerrainShaderVisible);
        Assert.InRange(terrainFadeOut.CurtainOpacity01, 0.01, 0.99);

        LandingTransitionFrame terrainBlack = LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 1.0);
        Assert.Equal(LandingRenderMode.TerrainOverlay, terrainBlack.Mode);
        Assert.True(terrainBlack.TerrainShaderVisible);
        Assert.Equal(1.0, terrainBlack.CurtainOpacity01, 12);

        // Старое условие непрозрачности оверлея: Descent >= 0.27.
        Assert.False(LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.26).OverlayOpaque);
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.27).OverlayOpaque);
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Descent, 0.02).Cancellable);
    }

    [Fact]
    public void LandingTransition_TakeoffModesAndOrbitalReturn()
    {
        LandingTransitionFrame start = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.0);
        Assert.Equal(LandingRenderMode.Surface, start.Mode);
        Assert.Equal(LandingStage.Liftoff, start.Stage);
        Assert.True(start.SurfaceVisible);
        Assert.True(start.ShowsSurface3D);
        Assert.False(start.OverlayOpaque);
        Assert.False(start.FlightWorldVisible);
        Assert.Equal(0.0, start.CurtainOpacity01, 12);
        Assert.Equal(1.0, start.AtmosphereBlend01, 12);
        Assert.True(start.InputLocked);
        Assert.False(start.Cancellable);

        LandingTransitionFrame surfaceFade = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.04);
        Assert.Equal(LandingRenderMode.Surface, surfaceFade.Mode);
        Assert.True(surfaceFade.SurfaceVisible);
        Assert.Equal(0.5, surfaceFade.CurtainOpacity01, 12);
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.079).ShowsSurface3D);
        Assert.False(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.08).ShowsSurface3D);

        LandingTransitionFrame shaderIn = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.10);
        Assert.Equal(LandingRenderMode.DescentOverlay, shaderIn.Mode);
        Assert.True(shaderIn.DescentShaderVisible);
        Assert.False(shaderIn.SurfaceVisible);
        Assert.True(shaderIn.OverlayOpaque);
        Assert.Equal(1.0, shaderIn.ShaderProgress01, 12);
        Assert.InRange(shaderIn.CurtainOpacity01, 0.01, 0.99);

        LandingTransitionFrame ascent = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.32);
        Assert.Equal(LandingRenderMode.DescentOverlay, ascent.Mode);
        Assert.Equal(LandingStage.Ascent, ascent.Stage);
        Assert.Equal(0.0, ascent.CurtainOpacity01, 12);
        Assert.Equal(1.0 - ((0.32 - 0.13) / (0.625 - 0.13)), ascent.ShaderProgress01, 12);

        LandingTransitionFrame shaderOut = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.58);
        Assert.Equal(LandingRenderMode.DescentOverlay, shaderOut.Mode);
        Assert.True(shaderOut.OverlayOpaque);
        Assert.InRange(shaderOut.CurtainOpacity01, 0.01, 0.99);
        Assert.InRange(shaderOut.ShaderProgress01, 0.0, 0.2);

        // Шейдер взлёта непрозрачен с 0.08 до 0.625 (включая шторку 0.08..0.13 поверх шейдера).
        Assert.False(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.079).OverlayOpaque);
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.08).OverlayOpaque);
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.129).OverlayOpaque);
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.13).OverlayOpaque);
        Assert.True(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.624).OverlayOpaque);
        Assert.False(LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.625).OverlayOpaque);

        LandingTransitionFrame orbitalReturn = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.65);
        Assert.Equal(LandingRenderMode.OrbitalReturn, orbitalReturn.Mode);
        Assert.Equal(LandingStage.Exit, orbitalReturn.Stage);
        Assert.False(orbitalReturn.OverlayOpaque);
        Assert.False(orbitalReturn.SurfaceVisible);
        Assert.True(orbitalReturn.FlightWorldVisible);
        Assert.InRange(orbitalReturn.CurtainOpacity01, 0.01, 0.99);
        Assert.InRange(orbitalReturn.AtmosphereBlend01, 0.01, 0.99);

        LandingTransitionFrame orbital = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 0.80);
        Assert.Equal(LandingRenderMode.Orbital, orbital.Mode);
        Assert.True(orbital.FlightWorldVisible);
        Assert.Equal(0.0, orbital.CurtainOpacity01, 12);
        Assert.InRange(orbital.AtmosphereBlend01, 0.0, 1.0);

        LandingTransitionFrame finished = LandingTransitionPolicy.Evaluate(LandingPhase.Takeoff, 1.0);
        Assert.Equal(LandingRenderMode.Orbital, finished.Mode);
        Assert.Equal(0.0, finished.AtmosphereBlend01, 12);
    }

    [Fact]
    public void LandingTransition_LandedAndNoneStates()
    {
        LandingTransitionFrame landed = LandingTransitionPolicy.Evaluate(LandingPhase.Landed, 1.0);
        Assert.Equal(LandingRenderMode.Surface, landed.Mode);
        Assert.Equal(LandingStage.Landed, landed.Stage);
        Assert.True(landed.SurfaceVisible);
        Assert.False(landed.OverlayOpaque);
        Assert.False(landed.DescentShaderVisible);
        Assert.False(landed.TerrainShaderVisible);
        Assert.False(landed.FlightWorldVisible);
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
