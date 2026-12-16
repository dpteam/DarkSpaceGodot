using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой логики посадки/поверхности: стадии и подсказки HUD, форматы, детерминированный
/// участок поверхности, контроллер прогулки, гравитация типа планеты, коллизии и взаимодействия.
/// </summary>
public sealed class LandingSurfaceTests
{
    private static LandingSnapshot Snapshot(
        LandingPhase phase,
        double progress,
        double altitudeKm = 0.0,
        double heat = 0.0,
        double gravityG = 1.0)
        => new(
            phase,
            0,
            progress,
            altitudeKm,
            heat,
            12.5,
            -45.25,
            90.0,
            LandingSiteKind.OpenGround,
            0xABCDEFUL,
            gravityG);

    [Fact]
    public void LandingPresentation_StagesFollowCoreTimelineBoundaries()
    {
        Assert.Equal(LandingStage.None, LandingPresentation.StageFor(LandingPhase.None, 0.0));
        Assert.Equal(LandingStage.Approach, LandingPresentation.StageFor(LandingPhase.Descent, 0.0));
        Assert.Equal(LandingStage.Approach, LandingPresentation.StageFor(LandingPhase.Descent, 0.2499));
        Assert.Equal(LandingStage.Entry, LandingPresentation.StageFor(LandingPhase.Descent, 0.25));
        Assert.Equal(LandingStage.Entry, LandingPresentation.StageFor(LandingPhase.Descent, 0.4999));
        Assert.Equal(LandingStage.Descent, LandingPresentation.StageFor(LandingPhase.Descent, 0.5));
        Assert.Equal(LandingStage.Descent, LandingPresentation.StageFor(LandingPhase.Descent, 0.8124));
        Assert.Equal(LandingStage.Touchdown, LandingPresentation.StageFor(LandingPhase.Descent, 0.8125));
        Assert.Equal(LandingStage.Touchdown, LandingPresentation.StageFor(LandingPhase.Descent, 1.0));
        Assert.Equal(LandingStage.Landed, LandingPresentation.StageFor(LandingPhase.Landed, 1.0));
        Assert.Equal(LandingStage.Liftoff, LandingPresentation.StageFor(LandingPhase.Takeoff, 0.0));
        Assert.Equal(LandingStage.Liftoff, LandingPresentation.StageFor(LandingPhase.Takeoff, 0.249));
        Assert.Equal(LandingStage.Ascent, LandingPresentation.StageFor(LandingPhase.Takeoff, 0.25));
        Assert.Equal(LandingStage.Ascent, LandingPresentation.StageFor(LandingPhase.Takeoff, 0.624));
        Assert.Equal(LandingStage.Exit, LandingPresentation.StageFor(LandingPhase.Takeoff, 0.625));
        Assert.Equal(LandingStage.Exit, LandingPresentation.StageFor(LandingPhase.Takeoff, 1.0));

        Assert.Equal("ЗАХОД НА ПОСАДКУ", LandingPresentation.StageTitle(LandingStage.Approach));
        Assert.Equal("ВХОД В АТМОСФЕРУ", LandingPresentation.StageTitle(LandingStage.Entry));
        Assert.Equal("СНИЖЕНИЕ", LandingPresentation.StageTitle(LandingStage.Descent));
        Assert.Equal("КАСАНИЕ", LandingPresentation.StageTitle(LandingStage.Touchdown));
        Assert.Equal("НА ПОВЕРХНОСТИ", LandingPresentation.StageTitle(LandingStage.Landed));
        Assert.Equal("ОТРЫВ ОТ ПОВЕРХНОСТИ", LandingPresentation.StageTitle(LandingStage.Liftoff));
        Assert.Equal("ВЗЛЁТ", LandingPresentation.StageTitle(LandingStage.Ascent));
        Assert.Equal("ВЫХОД НА ОРБИТУ", LandingPresentation.StageTitle(LandingStage.Exit));
        Assert.Equal(string.Empty, LandingPresentation.StageTitle(LandingStage.None));
    }

    [Fact]
    public void LandingPresentation_CancellableOnlyDuringApproach()
    {
        Assert.True(LandingPresentation.IsCancellable(LandingPhase.Descent, 0.0));
        Assert.True(LandingPresentation.IsCancellable(LandingPhase.Descent, 0.2499));
        Assert.False(LandingPresentation.IsCancellable(LandingPhase.Descent, 0.25));
        Assert.False(LandingPresentation.IsCancellable(LandingPhase.Descent, 0.6));
        Assert.False(LandingPresentation.IsCancellable(LandingPhase.Takeoff, 0.0));
        Assert.False(LandingPresentation.IsCancellable(LandingPhase.Landed, 1.0));
        Assert.False(LandingPresentation.IsCancellable(LandingPhase.None, 0.0));
    }

    [Fact]
    public void LandingPresentation_DescribeDescentShowsStageAltitudeHeatAndCancelHint()
    {
        LandingHudState approach = LandingPresentation.Describe(
            Snapshot(LandingPhase.Descent, 0.1, altitudeKm: 50.0, heat: 0.1),
            "Тестовая",
            fuel: 49.25,
            verticalSpeedKmPerSec: -125.0,
            canTakeOff: false,
            InputDeviceKind.KeyboardMouse,
            asciiOnly: false);

        Assert.True(approach.Visible);
        Assert.Equal(LandingStage.Approach, approach.Stage);
        Assert.Equal("ЗАХОД НА ПОСАДКУ", approach.Title);
        Assert.True(approach.Cancellable);
        Assert.Contains("АВТОПОСАДКА", approach.StatusLine);
        Assert.Contains("50.0 км", approach.StatusLine);
        Assert.Contains("-125 км/с", approach.StatusLine);
        Assert.Contains("ЗАХОД НА ПОСАДКУ", approach.TargetLine);
        Assert.Contains("10%", approach.TargetLine);
        Assert.Contains("отменить заход", approach.HelpLine);
        Assert.Contains("отменить заход", approach.PromptLine);
        Assert.Equal("НАГРЕВ ОБШИВКИ 10%", approach.HeatLine);

        LandingHudState entry = LandingPresentation.Describe(
            Snapshot(LandingPhase.Descent, 0.3, altitudeKm: 82.4, heat: 0.85),
            "Тестовая",
            fuel: 49.25,
            verticalSpeedKmPerSec: -18.4,
            canTakeOff: false,
            InputDeviceKind.KeyboardMouse,
            asciiOnly: false);
        Assert.Equal("ВХОД В АТМОСФЕРУ", entry.Title);
        Assert.False(entry.Cancellable);
        Assert.Equal("ПЕРЕГРЕВ ОБШИВКИ 85%", entry.HeatLine);
        Assert.Contains("ПЕРЕГРЕВ ОБШИВКИ", entry.TargetLine);
        Assert.Contains("точка невозврата", entry.HelpLine);
        Assert.Contains("АВТОПОСАДКА", entry.PromptLine);

        Assert.Equal(
            "СНИЖЕНИЕ",
            LandingPresentation.Describe(Snapshot(LandingPhase.Descent, 0.6), "П", 10, 0, false, InputDeviceKind.KeyboardMouse, false).Title);
        Assert.Equal(
            "КАСАНИЕ",
            LandingPresentation.Describe(Snapshot(LandingPhase.Descent, 0.9), "П", 10, 0, false, InputDeviceKind.KeyboardMouse, false).Title);
    }

    [Fact]
    public void LandingPresentation_DescribeTakeoffAndLandedPrompts()
    {
        LandingHudState liftoff = LandingPresentation.Describe(
            Snapshot(LandingPhase.Takeoff, 0.1, altitudeKm: 0.4),
            "П",
            48.0,
            0.2,
            false,
            InputDeviceKind.KeyboardMouse,
            false);
        Assert.Equal("ОТРЫВ ОТ ПОВЕРХНОСТИ", liftoff.Title);
        Assert.Contains("АВТОПИЛОТ", liftoff.StatusLine);
        Assert.False(liftoff.Cancellable);

        Assert.Equal(
            "ВЗЛЁТ",
            LandingPresentation.Describe(Snapshot(LandingPhase.Takeoff, 0.4, altitudeKm: 12), "П", 48, 0, false, InputDeviceKind.KeyboardMouse, false).Title);
        Assert.Equal(
            "ВЫХОД НА ОРБИТУ",
            LandingPresentation.Describe(Snapshot(LandingPhase.Takeoff, 0.8, altitudeKm: 500), "П", 48, 0, false, InputDeviceKind.KeyboardMouse, false).Title);

        LandingHudState keyboard = LandingPresentation.Describe(
            Snapshot(LandingPhase.Landed, 1.0, gravityG: 1.0),
            "Тестовая",
            48.0,
            0.0,
            canTakeOff: true,
            InputDeviceKind.KeyboardMouse,
            asciiOnly: false);
        Assert.True(keyboard.Landed);
        Assert.Equal("НА ПОВЕРХНОСТИ", keyboard.Title);
        Assert.Contains("[E] — выйти из корабля", keyboard.PromptLine);
        Assert.Contains("[F] — взлёт", keyboard.PromptLine);
        Assert.Contains("ПОСАДКА: Тестовая", keyboard.TargetLine);
        Assert.Contains("12.5° -45.3°", keyboard.TargetLine);
        Assert.Contains("g 1.00 (9.8 м/с²)", keyboard.StatusLine);
        Assert.False(keyboard.Cancellable);

        LandingHudState gamepad = LandingPresentation.Describe(
            Snapshot(LandingPhase.Landed, 1.0),
            "Тестовая",
            1.0,
            0.0,
            canTakeOff: false,
            InputDeviceKind.GamepadXbox,
            asciiOnly: true);
        Assert.Contains("(A) — выйти из корабля", gamepad.PromptLine);
        Assert.Contains("(X) — взлёт (мало топлива)", gamepad.PromptLine);

        LandingHudState hidden = LandingPresentation.Describe(
            LandingSnapshot.None,
            "П",
            50,
            0,
            true,
            InputDeviceKind.KeyboardMouse,
            false);
        Assert.False(hidden.Visible);
        Assert.Equal(LandingStage.None, hidden.Stage);
    }

    [Fact]
    public void LandingFormat_IsCultureIndependentAndBounded()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            Assert.Equal("12.3 км", LandingFormat.AltitudeKm(12.34));
            Assert.Equal("0.0 км", LandingFormat.AltitudeKm(-5.0));
            Assert.Equal("4.2 м", LandingFormat.AltitudeMeters(4.24));
            Assert.Equal("-18.4", LandingFormat.VerticalSpeedNumber(-18.4));
            Assert.Equal("+125", LandingFormat.VerticalSpeedNumber(125.3));
            Assert.Equal("-125 км/с", LandingFormat.VerticalSpeedKmPerSec(-124.7));
            Assert.Equal("42", LandingFormat.Percent(0.42));
            Assert.Equal("100", LandingFormat.Percent(5.0));
            Assert.Equal("0", LandingFormat.Percent(double.NaN));
            Assert.Equal("12.5° -45.3°", LandingFormat.Coordinates(12.5, -45.25));
            Assert.Equal("g 1.00 (9.8 м/с²)", LandingFormat.Gravity(1.0));
            Assert.Equal("49.3", LandingFormat.Fuel(49.25));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void SurfaceLayout_IsDeterministicAndPadIsFlat()
    {
        SurfaceLayout a = SurfaceLayoutGenerator.Create(0x1234UL, PlanetType.Oceanic, 1.0, 0xCAFEUL, LandingSiteKind.OpenGround);
        SurfaceLayout b = SurfaceLayoutGenerator.Create(0x1234UL, PlanetType.Oceanic, 1.0, 0xCAFEUL, LandingSiteKind.OpenGround);

        Assert.Equal(SurfaceLayoutGenerator.PoiCount, a.Points.Count);
        Assert.Equal(a.Points.Count, b.Points.Count);
        for (int i = 0; i < a.Points.Count; i++)
        {
            Assert.Equal(a.Points[i], b.Points[i]);
            Assert.InRange(a.Points[i].X, -a.WalkableLimitMeters, a.WalkableLimitMeters);
            Assert.InRange(a.Points[i].Z, -a.WalkableLimitMeters, a.WalkableLimitMeters);
            double dx = a.Points[i].X - a.SpawnX;
            double dz = a.Points[i].Z - a.SpawnZ;
            Assert.True(Math.Sqrt((dx * dx) + (dz * dz)) >= 6.0 - 1e-9, "Точки не должны стоять на точке выхода.");
            Assert.Equal(a.HeightAt(a.Points[i].X, a.Points[i].Z), a.Points[i].HeightMeters, 12);
        }

        Assert.Equal(0.0, a.HeightAt(0.0, 0.0), 12);
        Assert.Equal(0.0, a.HeightAt(4.0, -3.0), 12);
        Assert.True(double.IsFinite(a.HeightAt(100.0, -80.0)));
        Assert.InRange(a.HeightAt(140.0, 120.0), -3.5, 16.0);

        SurfaceLayout otherSeed = SurfaceLayoutGenerator.Create(0x1234UL, PlanetType.Oceanic, 1.0, 0xCAFFUL, LandingSiteKind.OpenGround);
        bool anyDifference = false;
        for (int i = 0; i < 16; i++)
        {
            double x = 20.0 + (i * 5.0);
            double z = -30.0 + (i * 3.0);
            if (Math.Abs(a.HeightAt(x, z) - otherSeed.HeightAt(x, z)) > 1e-9)
            {
                anyDifference = true;
                break;
            }
        }

        Assert.True(anyDifference, "Разные сиды площадки должны давать разный рельеф.");
    }

    [Fact]
    public void SurfaceLayout_LiquidDependsOnPlanetType()
    {
        Assert.Equal(SurfaceLiquid.Water, SurfaceLayoutGenerator.LiquidFor(PlanetType.Oceanic));
        Assert.Equal(SurfaceLiquid.Water, SurfaceLayoutGenerator.LiquidFor(PlanetType.Jungle));
        Assert.Equal(SurfaceLiquid.Lava, SurfaceLayoutGenerator.LiquidFor(PlanetType.Volcanic));
        Assert.Equal(SurfaceLiquid.Acid, SurfaceLayoutGenerator.LiquidFor(PlanetType.Toxic));
        Assert.Equal(SurfaceLiquid.Acid, SurfaceLayoutGenerator.LiquidFor(PlanetType.Radioactive));
        Assert.Equal(SurfaceLiquid.None, SurfaceLayoutGenerator.LiquidFor(PlanetType.Rocky));
        Assert.Equal(SurfaceLiquid.None, SurfaceLayoutGenerator.LiquidFor(PlanetType.Desert));
        Assert.Equal(SurfaceLiquid.None, SurfaceLayoutGenerator.LiquidFor(PlanetType.Ice));
        Assert.Equal(SurfaceLiquid.None, SurfaceLayoutGenerator.LiquidFor(PlanetType.Exotic));

        SurfaceLayout water = SurfaceLayoutGenerator.Create(1UL, PlanetType.Oceanic, 1.0, 42UL, LandingSiteKind.OpenGround);
        Assert.True(water.WalkableHeight(0.0, 0.0) >= 0.0);
        for (int i = 0; i < 32; i++)
        {
            double x = -140.0 + (i * 9.0);
            double z = (i % 2 == 0) ? 70.0 : -90.0;
            Assert.True(water.WalkableHeight(x, z) >= water.LiquidLevelMeters + 0.04 - 1e-12);
        }
    }

    [Fact]
    public void SurfaceWalker_MovesJumpAndFollowsTerrain()
    {
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(7UL, PlanetType.Rocky, 1.0, 99UL, LandingSiteKind.OpenGround);
        var walker = new SurfaceWalker();
        walker.Reset(layout);
        Assert.True(walker.Grounded);
        Assert.Equal(layout.SpawnX, walker.X, 12);
        Assert.Equal(layout.SpawnZ, walker.Z, 12);
        Assert.Equal(layout.WalkableHeight(walker.X, walker.Z), walker.Y, 12);

        // Идём вперёд (взгляд на корабль, −X) 0.5 с: смещаемся к кораблю, но не внутрь коллайдера.
        var input = new SurfaceWalkInput(0.0, 1.0, layout.SpawnYawRadians, Sprint: false, JumpPressed: false);
        for (int i = 0; i < 30; i++)
        {
            walker.Step(input, 1.0 / 60.0, layout);
        }

        Assert.True(walker.X < layout.SpawnX - 0.5);
        Assert.True(layout.DistanceToShipHull(walker.X, walker.Z) >= SurfaceWalker.PlayerRadius - 1e-9);

        // Отходим от корабля и прыгаем: подъём и приземление на рельеф.
        var away = new SurfaceWalkInput(0.0, -1.0, layout.SpawnYawRadians, Sprint: true, JumpPressed: false);
        for (int i = 0; i < 60; i++)
        {
            walker.Step(away, 1.0 / 60.0, layout);
        }

        Assert.True(walker.HorizontalSpeed > 1.0);
        Assert.True(walker.X > layout.SpawnX + 0.5);

        double groundBeforeJump = layout.WalkableHeight(walker.X, walker.Z);
        double maxY = walker.Y;
        var jump = away with { JumpPressed = true };
        walker.Step(jump, 1.0 / 60.0, layout);
        Assert.False(walker.Grounded);
        for (int i = 0; i < 90; i++)
        {
            walker.Step(away, 1.0 / 60.0, layout);
            maxY = Math.Max(maxY, walker.Y);
        }

        Assert.True(maxY > groundBeforeJump + 0.6, "Прыжок на 1g должен поднимать колобка заметно выше земли.");
        Assert.True(walker.Grounded, "После прыжка колобок должен приземлиться.");
        Assert.Equal(layout.WalkableHeight(walker.X, walker.Z), walker.Y, 12);
    }

    [Fact]
    public void SurfaceWalker_GravityOfPlanetChangesJumpHeight()
    {
        double lowG = SurfacePhysics.JumpHeightMeters(0.4);
        double earthG = SurfacePhysics.JumpHeightMeters(1.0);
        double highG = SurfacePhysics.JumpHeightMeters(2.2);

        Assert.True(lowG > earthG && earthG > highG);
        Assert.InRange(earthG, 0.8, 1.4);
        Assert.Equal(
            SurfacePhysics.JumpSpeedMetersPerSecond * SurfacePhysics.JumpSpeedMetersPerSecond / (2.0 * SurfacePhysics.GravityMetersPerSecondSquared(1.0)),
            earthG,
            12);

        // Прыжок в контроллере на 0.4g поднимает выше, чем на 2.2g (одинаковый импульс, разная гравитация).
        double SimulateApex(double gravityG)
        {
            SurfaceLayout layout = SurfaceLayoutGenerator.Create(3UL, PlanetType.Rocky, gravityG, 5UL, LandingSiteKind.OpenGround);
            var walker = new SurfaceWalker();
            walker.Reset(layout);
            double startY = walker.Y;
            double apex = startY;
            var jump = new SurfaceWalkInput(0.0, 0.0, layout.SpawnYawRadians, Sprint: false, JumpPressed: true);
            walker.Step(jump, 1.0 / 60.0, layout);
            var idle = new SurfaceWalkInput(0.0, 0.0, layout.SpawnYawRadians, Sprint: false, JumpPressed: false);
            for (int i = 0; i < 240 && (!walker.Grounded || i < 2); i++)
            {
                walker.Step(idle, 1.0 / 60.0, layout);
                apex = Math.Max(apex, walker.Y);
            }

            return apex - startY;
        }

        double lowApex = SimulateApex(0.4);
        double highApex = SimulateApex(2.2);
        Assert.True(lowApex > highApex * 1.8, $"На 0.4g прыжок ({lowApex:F2} м) должен быть заметно выше, чем на 2.2g ({highApex:F2} м).");
    }

    [Fact]
    public void SurfaceWalker_SprintFasterAndBoundsClamp()
    {
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(11UL, PlanetType.Desert, 1.0, 13UL, LandingSiteKind.OpenGround);
        var walk = new SurfaceWalker();
        var sprint = new SurfaceWalker();
        walk.Reset(layout);
        sprint.Reset(layout);
        var walkInput = new SurfaceWalkInput(0.0, -1.0, layout.SpawnYawRadians, Sprint: false, JumpPressed: false);
        var sprintInput = walkInput with { Sprint = true };
        for (int i = 0; i < 90; i++)
        {
            walk.Step(walkInput, 1.0 / 60.0, layout);
            sprint.Step(sprintInput, 1.0 / 60.0, layout);
        }

        Assert.True(sprint.HorizontalSpeed > walk.HorizontalSpeed + 0.5);

        // Уходим далеко вбок: позиция остаётся в границах участка.
        var farInput = new SurfaceWalkInput(-1.0, -1.0, layout.SpawnYawRadians, Sprint: true, JumpPressed: false);
        var far = new SurfaceWalker();
        far.Reset(layout);
        for (int i = 0; i < 4000; i++)
        {
            far.Step(farInput, 1.0 / 60.0, layout);
        }

        Assert.True(layout.IsWithinWalkableBounds(far.X, far.Z));
        Assert.InRange(far.X, -layout.WalkableLimitMeters - 1e-9, layout.WalkableLimitMeters + 1e-9);
        Assert.InRange(far.Z, -layout.WalkableLimitMeters - 1e-9, layout.WalkableLimitMeters + 1e-9);
        Assert.Equal(layout.WalkableHeight(far.X, far.Z), far.Y, 12);
    }

    [Fact]
    public void SurfaceWalker_CollidesWithPoi_AndCollectedPointStopsBlocking()
    {
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(21UL, PlanetType.Rocky, 1.0, 77UL, LandingSiteKind.OpenGround);
        SurfacePointOfInterest rock = default;
        for (int i = 0; i < layout.Points.Count; i++)
        {
            if (layout.Points[i].Kind == SurfacePoiKind.Rock)
            {
                rock = layout.Points[i];
                break;
            }
        }

        Assert.True(rock.CollisionRadius > 0.0);
        var walker = new SurfaceWalker();
        // Ставим колобка рядом с валуном и идём в него.
        double startX = rock.X + 2.5;
        double startZ = rock.Z;
        walker.Reset(layout, startX, startZ);
        var push = new SurfaceWalkInput(-1.0, 0.0, 0.0, Sprint: false, JumpPressed: false);
        // Камера с yaw=0: вправо = +X; MoveX=-1 даёт направление −X (к валуну).
        for (int i = 0; i < 120; i++)
        {
            walker.Step(push, 1.0 / 60.0, layout);
        }

        double distance = Math.Sqrt(((walker.X - rock.X) * (walker.X - rock.X)) + ((walker.Z - rock.Z) * (walker.Z - rock.Z)));
        Assert.True(distance >= rock.CollisionRadius + SurfaceWalker.PlayerRadius - 1e-6,
            $"Колобок прошёл сквозь валун: distance={distance}.");

        // После «сбора» точки её коллайдер исчезает — можно пройти на её место.
        var collected = new HashSet<string>(StringComparer.Ordinal) { rock.Id };
        walker.Reset(layout, startX, startZ);
        for (int i = 0; i < 45; i++)
        {
            walker.Step(push, 1.0 / 60.0, layout, collected);
        }

        double distanceAfter = Math.Sqrt(((walker.X - rock.X) * (walker.X - rock.X)) + ((walker.Z - rock.Z) * (walker.Z - rock.Z)));
        Assert.True(distanceAfter < rock.CollisionRadius + SurfaceWalker.PlayerRadius - 0.2,
            "Собранная точка не должна больше блокировать проход.");
    }

    [Fact]
    public void SurfaceInteraction_FindsNearestCandidateAndCollectsOnce()
    {
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(31UL, PlanetType.Jungle, 1.04, 55UL, LandingSiteKind.OpenGround);
        var state = new SurfaceSessionState();

        SurfaceInteractTarget? atSpawn = SurfaceInteraction.FindCandidate(layout, state, layout.SpawnX, layout.SpawnZ);
        Assert.NotNull(atSpawn);
        Assert.Equal(SurfaceInteractKind.Ship, atSpawn!.Value.Kind);
        Assert.Equal(SurfaceInteraction.ShipId, atSpawn.Value.Id);
        SurfaceInteractResult enter = SurfaceInteraction.Interact(layout, state, atSpawn.Value);
        Assert.True(enter.EnterShip);
        Assert.False(enter.CollectedNow);

        int collectibles = SurfaceInteraction.TotalCollectibles(layout);
        Assert.Equal(5, collectibles);

        SurfacePointOfInterest crystal = default;
        for (int i = 0; i < layout.Points.Count; i++)
        {
            if (layout.Points[i].Kind == SurfacePoiKind.Crystal)
            {
                crystal = layout.Points[i];
                break;
            }
        }

        SurfaceInteractTarget? nearCrystal = SurfaceInteraction.FindCandidate(layout, state, crystal.X + 1.0, crystal.Z);
        Assert.NotNull(nearCrystal);
        Assert.Equal(SurfaceInteractKind.PointOfInterest, nearCrystal!.Value.Kind);
        Assert.Equal(crystal.Id, nearCrystal.Value.Id);
        Assert.True(nearCrystal.Value.Collectible);

        SurfaceInteractResult first = SurfaceInteraction.Interact(layout, state, nearCrystal.Value);
        Assert.True(first.CollectedNow);
        Assert.True(first.FirstInteraction);
        Assert.Equal(crystal.Message, first.Message);
        Assert.True(state.IsCollected(crystal.Id));
        Assert.Equal(1, state.CollectedCount);

        // Собранная точка исчезает из кандидатов, повторное взаимодействие не увеличивает счётчик.
        Assert.Null(SurfaceInteraction.FindCandidate(layout, state, crystal.X, crystal.Z));
        SurfaceInteractResult repeat = SurfaceInteraction.Interact(layout, state, nearCrystal.Value);
        Assert.False(repeat.CollectedNow);
        Assert.Equal(1, state.CollectedCount);

        // Маяк осматривается, но остаётся на месте.
        SurfacePointOfInterest beacon = default;
        for (int i = 0; i < layout.Points.Count; i++)
        {
            if (layout.Points[i].Kind == SurfacePoiKind.Beacon)
            {
                beacon = layout.Points[i];
                break;
            }
        }

        SurfaceInteractTarget? nearBeacon = SurfaceInteraction.FindCandidate(layout, state, beacon.X + 0.5, beacon.Z);
        Assert.NotNull(nearBeacon);
        Assert.False(nearBeacon!.Value.Collectible);
        SurfaceInteractResult beaconResult = SurfaceInteraction.Interact(layout, state, nearBeacon.Value);
        Assert.False(beaconResult.CollectedNow);
        Assert.True(beaconResult.FirstInteraction);
        Assert.Contains("Маяк", beaconResult.Message);
        Assert.NotNull(SurfaceInteraction.FindCandidate(layout, state, beacon.X + 0.5, beacon.Z));

        state.Clear();
        Assert.Equal(0, state.CollectedCount);
        Assert.Empty(state.CollectedIds);
        Assert.Empty(state.InspectedIds);
    }

    [Fact]
    public void SurfaceHudFormatter_FormatsStatusPromptAndControls()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            Assert.Equal("3.4 м/с", SurfaceHudFormatter.SpeedMetersPerSecond(3.36));
            Assert.Equal("+15°C", SurfaceHudFormatter.Temperature(15.2));
            Assert.Equal("-120°C", SurfaceHudFormatter.Temperature(-120.0));
            Assert.Equal("Находки 2/5", SurfaceHudFormatter.Collected(2, 5));
            Assert.Equal("Находки 5/5", SurfaceHudFormatter.Collected(9, 5));
            Assert.Equal("07:42", SurfaceHudFormatter.TimeRemaining(462.4));
            Assert.Equal("00:00", SurfaceHudFormatter.TimeRemaining(-1.0));
            Assert.Contains("[E]", SurfaceHudFormatter.Prompt("Сесть в корабль", InputAction.UiInteract, InputDeviceKind.KeyboardMouse, false));
            Assert.Contains("(A)", SurfaceHudFormatter.Prompt("Сесть в корабль", InputAction.UiInteract, InputDeviceKind.GamepadXbox, true));
            Assert.Contains("WASD", SurfaceHudFormatter.ControlsHint(InputDeviceKind.KeyboardMouse, false));
            string status = SurfaceHudFormatter.StatusLine("Тестовая", 1.0, 2.0, 1.0, 12.0, 0.5, 3.4);
            Assert.Contains("Тестовая", status);
            Assert.Contains("1.0° 2.0°", status);
            Assert.Contains("12°C", status);
            Assert.Contains("0.5 м", status);
            Assert.Contains("3.4 м/с", status);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
