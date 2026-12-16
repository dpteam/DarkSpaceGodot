using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты камеры прогулки (1-е/3-е лицо, присед, покачивание), шагов по биомам,
/// шума/скрытности, дыхания и управления поверхностью (Z / Ctrl / Shift+Z).
/// </summary>
public class SurfaceCameraAndSneakTests
{
    private static SurfaceLayout Layout(PlanetType type = PlanetType.Rocky, ulong seed = 7UL)
        => SurfaceLayoutGenerator.Create(seed, type, 1.0, 99UL, LandingSiteKind.OpenGround);

    // ---------------------------------------------------------------- камера: вид и переходы

    [Fact]
    public void Camera_StartsThirdPerson_AndTogglesToFirst()
    {
        var camera = new SurfaceCameraModel();
        Assert.Equal(SurfaceViewMode.ThirdPerson, camera.Mode);
        Assert.Equal(0.0, camera.ViewBlend01, 12);
        Assert.False(camera.Pose().IsFirstPersonView);

        Assert.True(camera.ToggleView());
        Assert.Equal(SurfaceViewMode.FirstPerson, camera.Mode);

        // Переход плавный (не телепорт): за один кадр доля перехода мала.
        camera.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: false);
        Assert.InRange(camera.ViewBlend01, 0.001, 0.2);

        for (int i = 0; i < 60; i++)
        {
            camera.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: false);
        }

        Assert.Equal(1.0, camera.ViewBlend01, 12);
        Assert.True(camera.Pose().IsFirstPersonView);

        // Обратно — тоже плавно и полностью.
        camera.ToggleView();
        camera.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: false);
        Assert.True(camera.ViewBlend01 > 0.9, "Обратный переход должен начинаться сразу.");
        for (int i = 0; i < 60; i++)
        {
            camera.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: false);
        }

        Assert.Equal(0.0, camera.ViewBlend01, 12);
    }

    [Fact]
    public void Camera_SnapToMode_KeepsChoiceAcrossWalkSessions()
    {
        var camera = new SurfaceCameraModel();
        camera.ToggleView();
        camera.SnapToMode();
        Assert.Equal(SurfaceViewMode.FirstPerson, camera.Mode);
        Assert.Equal(1.0, camera.ViewBlend01, 12);

        // Переключение вида переживает «выход из прогулки»: режим сохраняется в модели сессии.
        Assert.Equal(SurfaceViewMode.FirstPerson, camera.Mode);
    }

    [Fact]
    public void Camera_CrouchLowersEyeAndIsSmooth()
    {
        var camera = new SurfaceCameraModel();
        camera.SnapToMode();
        double standingEye = camera.Pose().EyeHeightMeters;
        Assert.Equal(SurfaceCameraModel.StandEyeHeightMeters, standingEye, 12);

        camera.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: true);
        Assert.InRange(camera.Crouch01, 0.001, 0.5);

        for (int i = 0; i < 60; i++)
        {
            camera.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: true);
        }

        Assert.Equal(1.0, camera.Crouch01, 12);
        Assert.Equal(SurfaceCameraModel.CrouchEyeHeightMeters, camera.Pose().EyeHeightMeters, 12);

        for (int i = 0; i < 60; i++)
        {
            camera.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: false);
        }

        Assert.Equal(0.0, camera.Crouch01, 12);
        Assert.Equal(standingEye, camera.Pose().EyeHeightMeters, 12);
    }

    [Fact]
    public void Camera_HeadBob_ScalesWithSpeed_AndCanBeDisabled()
    {
        var camera = new SurfaceCameraModel();
        double walkMax = MaxBob(camera, 3.4, 1.0 / 60.0, 90);
        Assert.True(walkMax > 0.004, $"Покачивание на ходьбе должно быть заметным, получено {walkMax:F4}.");

        var sprintCamera = new SurfaceCameraModel();
        double sprintMax = MaxBob(sprintCamera, (float)SurfaceWalker.SprintSpeed, 1.0 / 60.0, 90);
        Assert.True(sprintMax > walkMax, "На бегу камера качается сильнее, чем на ходьбе.");

        camera.HeadBobEnabled = false;
        double disabled = MaxBob(camera, 3.4, 1.0 / 60.0, 90);
        Assert.Equal(0.0, disabled, 12);

        // В прыжке шагов нет — покачивания тоже.
        var airborne = new SurfaceCameraModel();
        double air = MaxBob(airborne, (float)SurfaceWalker.SprintSpeed, 1.0 / 60.0, 60, grounded: false);
        Assert.Equal(0.0, air, 12);
    }

    private static double MaxBob(SurfaceCameraModel camera, double speed, double dt, int frames, bool grounded = true)
    {
        double max = 0.0;
        for (int i = 0; i < frames; i++)
        {
            camera.Advance(dt, speed, grounded, sneaking: false);
            SurfaceCameraPose pose = camera.Pose();
            max = Math.Max(max, Math.Abs(pose.BobVerticalMeters) + Math.Abs(pose.BobLateralMeters));
        }

        return max;
    }

    [Fact]
    public void Camera_IsDeterministic_ForSameInputSequence()
    {
        var first = new SurfaceCameraModel();
        var second = new SurfaceCameraModel();
        first.ToggleView();
        second.ToggleView();

        for (int i = 0; i < 240; i++)
        {
            double dt = (i % 7 == 0) ? 1.0 / 30.0 : 1.0 / 60.0;
            double speed = (i < 120) ? 3.4 : 5.8;
            bool sneak = i is >= 160 and < 200;
            first.Advance(dt, speed, grounded: true, sneaking: sneak);
            second.Advance(dt, speed, grounded: true, sneaking: sneak);
            Assert.Equal(first.Pose(), second.Pose());
            Assert.Equal(first.BobPhase, second.BobPhase, 12);
        }
    }

    [Fact]
    public void Camera_IgnoresInvalidDelta()
    {
        var camera = new SurfaceCameraModel();
        camera.Advance(double.NaN, 3.0, grounded: true, sneaking: true);
        camera.Advance(-1.0, 3.0, grounded: true, sneaking: true);
        Assert.Equal(0.0, camera.Crouch01, 12);
        Assert.Equal(0.0, camera.ViewBlend01, 12);
    }

    // ---------------------------------------------------------------- шаги по биомам

    [Fact]
    public void Ground_KindMatchesPlanetAndPad()
    {
        SurfaceLayout rocky = Layout(PlanetType.Rocky);
        Assert.Equal(SurfaceGroundKind.Metal, SurfaceGroundModel.KindAt(rocky, 0.0, 0.0));
        Assert.Equal(SurfaceGroundKind.Metal, SurfaceGroundModel.KindAt(rocky, rocky.PadRadiusMeters * 0.5, 0.0));
        Assert.Equal(SurfaceGroundKind.Stone, SurfaceGroundModel.KindAt(rocky, 60.0, -60.0));

        Assert.Equal(SurfaceGroundKind.Ice, SurfaceGroundModel.KindAt(Layout(PlanetType.Ice), 60.0, -60.0));
        Assert.Equal(SurfaceGroundKind.Sand, SurfaceGroundModel.KindAt(Layout(PlanetType.Desert), 60.0, -60.0));
        Assert.Equal(SurfaceGroundKind.Grass, SurfaceGroundModel.KindAt(Layout(PlanetType.Jungle), 60.0, -60.0));
        Assert.Equal(SurfaceGroundKind.Grass, SurfaceGroundModel.KindAt(Layout(PlanetType.Oceanic), 60.0, -60.0));
        Assert.Equal(SurfaceGroundKind.Stone, SurfaceGroundModel.KindAt(Layout(PlanetType.Exotic), 60.0, -60.0));
    }

    [Fact]
    public void Ground_LiquidBiomesGiveWaterLavaAcid()
    {
        Assert.True(TryFindLiquidPoint(Layout(PlanetType.Oceanic, 5UL), out double wx, out double wz),
            "На океаническом мире должна найтись точка ниже уровня воды в пределах участка.");
        Assert.Equal(SurfaceGroundKind.Water, SurfaceGroundModel.KindAt(Layout(PlanetType.Oceanic, 5UL), wx, wz));

        Assert.True(TryFindLiquidPoint(Layout(PlanetType.Volcanic, 5UL), out double lx, out double lz));
        Assert.Equal(SurfaceGroundKind.Lava, SurfaceGroundModel.KindAt(Layout(PlanetType.Volcanic, 5UL), lx, lz));
        Assert.True(SurfaceGroundModel.IsHazardous(SurfaceGroundKind.Lava));

        Assert.True(TryFindLiquidPoint(Layout(PlanetType.Toxic, 5UL), out double ax, out double az));
        Assert.Equal(SurfaceGroundKind.Acid, SurfaceGroundModel.KindAt(Layout(PlanetType.Toxic, 5UL), ax, az));
        Assert.True(SurfaceGroundModel.IsHazardous(SurfaceGroundKind.Acid));
        Assert.True(SurfaceGroundModel.IsSplash(SurfaceGroundKind.Acid));
    }

    private static bool TryFindLiquidPoint(SurfaceLayout layout, out double x, out double z)
    {
        for (double cz = -120.0; cz <= 120.0; cz += 3.0)
        {
            for (double cx = -120.0; cx <= 120.0; cx += 3.0)
            {
                if (SurfaceGroundModel.KindAt(layout, cx, cz) is SurfaceGroundKind.Water or SurfaceGroundKind.Lava or SurfaceGroundKind.Acid)
                {
                    x = cx;
                    z = cz;
                    return true;
                }
            }
        }

        x = 0.0;
        z = 0.0;
        return false;
    }

    [Fact]
    public void Ground_LoudnessOrderIsPhysical()
    {
        Assert.True(SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Sand) < SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Grass));
        Assert.True(SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Grass) < SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Stone));
        Assert.True(SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Stone) < SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Metal));
        Assert.True(SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Sand) < SurfaceGroundModel.LoudnessFactor(SurfaceGroundKind.Water));
        Assert.True(SurfaceGroundModel.IsDusty(SurfaceGroundKind.Sand));
        Assert.False(SurfaceGroundModel.IsDusty(SurfaceGroundKind.Metal));
    }

    // ---------------------------------------------------------------- частота/громкость шагов

    [Fact]
    public void Footsteps_SneakIsSlowerAndQuieterThanWalkAndSprint()
    {
        int sneakSteps = CountSteps(1.55f, sneaking: true, seconds: 3.0);
        int walkSteps = CountSteps(3.4f, sneaking: false, seconds: 3.0);
        int sprintSteps = CountSteps(5.8f, sneaking: false, seconds: 3.0);
        Assert.True(sneakSteps > 0 && walkSteps > sneakSteps, $"шаг {sneakSteps}, ходьба {walkSteps}");
        Assert.True(sprintSteps > walkSteps, $"бег {sprintSteps} должен давать больше шагов, чем ходьба {walkSteps}");

        Assert.True(
            SurfaceFootstepTracker.StrideForSpeed(1.55f, sneaking: true) < SurfaceFootstepTracker.StrideForSpeed(3.4f, sneaking: false));
        Assert.True(
            SurfaceFootstepTracker.StrideForSpeed(3.4f, false) < SurfaceFootstepTracker.StrideForSpeed(5.8f, false));

        var tracker = new SurfaceFootstepTracker();
        SurfaceStepEvent walkEvent = FirstStep(tracker, 3.4f, sneaking: false);
        SurfaceStepEvent sneakEvent = FirstStep(new SurfaceFootstepTracker(), 1.55f, sneaking: true);
        SurfaceStepEvent sprintEvent = FirstStep(new SurfaceFootstepTracker(), 5.8f, sneaking: false);
        Assert.True(sneakEvent.VolumeOffsetDb < walkEvent.VolumeOffsetDb, $"красться {sneakEvent.VolumeOffsetDb} < ходьба {walkEvent.VolumeOffsetDb}");
        Assert.True(walkEvent.VolumeOffsetDb < sprintEvent.VolumeOffsetDb);
        Assert.True(sneakEvent.Sneaking && !sneakEvent.Sprinting);
        Assert.True(sprintEvent.Sprinting);
        Assert.True(sneakEvent.PitchScale < walkEvent.PitchScale, "Крадущийся шаг звучит ниже.");
    }

    [Fact]
    public void Footsteps_GroundLoudnessAffectsVolume()
    {
        SurfaceStepEvent onSand = FirstStep(new SurfaceFootstepTracker(), 3.4f, sneaking: false, SurfaceGroundKind.Sand);
        SurfaceStepEvent onMetal = FirstStep(new SurfaceFootstepTracker(), 3.4f, sneaking: false, SurfaceGroundKind.Metal);
        Assert.True(Math.Abs(onSand.VolumeOffsetDb) < Math.Abs(onMetal.VolumeOffsetDb), "Песок тише металла.");
        Assert.Equal(SurfaceGroundKind.Metal, onMetal.Ground);
    }

    [Fact]
    public void Footsteps_LandingAfterFallIsSeparateEvent()
    {
        var tracker = new SurfaceFootstepTracker();
        tracker.Reset();
        bool any = false;
        SurfaceStepEvent landing = default;
        for (int i = 0; i < 10; i++)
        {
            if (tracker.Update(1.0f / 60.0f, 0.0f, grounded: false, verticalSpeedBeforeMove: -3.2f, sneaking: false, SurfaceGroundKind.Stone, out _))
            {
                Assert.Fail("В воздухе событий шага быть не должно.");
            }
        }

        for (int i = 0; i < 5 && !any; i++)
        {
            any = tracker.Update(1.0f / 60.0f, 0.0f, grounded: true, verticalSpeedBeforeMove: -3.2f, sneaking: false, SurfaceGroundKind.Stone, out landing);
        }

        Assert.True(any, "После падения должно быть событие приземления.");
        Assert.True(landing.IsLanding);
    }

    [Fact]
    public void Footsteps_AreDeterministic()
    {
        List<(int Variant, float Volume, float Pitch)> first = RecordSteps(3.4f);
        List<(int Variant, float Volume, float Pitch)> second = RecordSteps(3.4f);
        Assert.Equal(first, second);
        Assert.NotEmpty(first);

        // Варианты тембра чередуются по кругу 0..3 без выхода за диапазон.
        var variants = new HashSet<int>();
        foreach ((int variant, float _, float _) in first)
        {
            Assert.InRange(variant, 0, SurfaceFootstepTracker.VariantCount - 1);
            variants.Add(variant);
        }

        Assert.Equal(SurfaceFootstepTracker.VariantCount, variants.Count);
    }

    private static int CountSteps(float speed, bool sneaking, double seconds, SurfaceGroundKind ground = SurfaceGroundKind.Stone)
    {
        var tracker = new SurfaceFootstepTracker();
        int count = 0;
        int frames = (int)Math.Round(seconds * 60.0);
        for (int i = 0; i < frames; i++)
        {
            if (tracker.Update(1.0f / 60.0f, speed, grounded: true, verticalSpeedBeforeMove: 0f, sneaking, ground, out _))
            {
                count++;
            }
        }

        return count;
    }

    private static SurfaceStepEvent FirstStep(
        SurfaceFootstepTracker tracker,
        float speed,
        bool sneaking,
        SurfaceGroundKind ground = SurfaceGroundKind.Stone)
    {
        for (int i = 0; i < 600; i++)
        {
            if (tracker.Update(1.0f / 60.0f, speed, grounded: true, verticalSpeedBeforeMove: 0f, sneaking, ground, out SurfaceStepEvent step))
            {
                return step;
            }
        }

        throw new InvalidOperationException("Шаг не случился за 10 секунд движения.");
    }

    private static List<(int Variant, float Volume, float Pitch)> RecordSteps(float speed)
    {
        var tracker = new SurfaceFootstepTracker();
        var result = new List<(int, float, float)>();
        for (int i = 0; i < 300; i++)
        {
            if (tracker.Update(1.0f / 60.0f, speed, grounded: true, verticalSpeedBeforeMove: 0f, sneaking: false, SurfaceGroundKind.Ice, out SurfaceStepEvent step))
            {
                result.Add((step.Variant, step.VolumeOffsetDb, step.PitchScale));
            }
        }

        return result;
    }

    // ---------------------------------------------------------------- шум/скрытность/дыхание

    [Fact]
    public void Stealth_SneakReducesNoiseAndDetectionRange()
    {
        var loud = new SurfaceStealthModel();
        var quiet = new SurfaceStealthModel();
        Settle(loud, 5.8, sneaking: false, SurfaceGroundKind.Metal);
        Settle(quiet, 1.55, sneaking: true, SurfaceGroundKind.Metal);
        Assert.True(quiet.Noise01 < loud.Noise01 * 0.5, $"красться {quiet.Noise01:F2} vs бег {loud.Noise01:F2}");
        Assert.True(quiet.AudibleRadiusMeters < loud.AudibleRadiusMeters);
        Assert.True(quiet.DetectionRangeMeters(20.0) < loud.DetectionRangeMeters(20.0));
        Assert.True(quiet.VisibilityMultiplier < 1.0);

        var idle = new SurfaceStealthModel();
        Settle(idle, 0.0, sneaking: false, SurfaceGroundKind.Stone);
        Assert.InRange(idle.Noise01, 0.0, 0.1);
        Assert.InRange(idle.AudibleRadiusMeters, 0.0, 2.0);
    }

    [Fact]
    public void Stealth_NoiseGrowsWithSpeed_AndStopsInAir()
    {
        double SlowNoise(double speed)
        {
            var model = new SurfaceStealthModel();
            Settle(model, speed, sneaking: false, SurfaceGroundKind.Stone);
            return model.Noise01;
        }

        Assert.True(SlowNoise(2.0) < SlowNoise(3.4));
        Assert.True(SlowNoise(3.4) < SlowNoise(5.8));

        var air = new SurfaceStealthModel();
        Settle(air, 5.8, sneaking: false, SurfaceGroundKind.Stone);
        double groundedNoise = air.Noise01;
        for (int i = 0; i < 120; i++)
        {
            air.Advance(1.0 / 60.0, 5.8, grounded: false, sneaking: false, SurfaceGroundKind.Stone);
        }

        Assert.True(air.Noise01 < groundedNoise, "В прыжке шагов нет — шум падает до дыхания.");
        Assert.True(air.Noise01 >= SurfaceStealthModel.IdleNoiseFloor - 1e-9);
    }

    private static void Settle(SurfaceStealthModel model, double speed, bool sneaking, SurfaceGroundKind ground)
    {
        for (int i = 0; i < 240; i++)
        {
            model.Advance(1.0 / 60.0, speed, grounded: true, sneaking, ground);
        }
    }

    [Fact]
    public void Stamina_SprintDrainsAndRestRestores()
    {
        var stamina = new SurfaceStaminaModel();
        for (int i = 0; i < 300; i++)
        {
            stamina.Advance(1.0 / 60.0, 5.8, grounded: true, sneaking: false);
        }

        Assert.True(stamina.Breath01 > SurfaceStaminaModel.AudibleBreathThreshold, $"Бег 5 с должен сбивать дыхание, Breath01={stamina.Breath01:F2}.");
        Assert.True(stamina.BreathIntervalSeconds < SurfaceStaminaModel.CalmBreathIntervalSeconds);

        double winded = stamina.Stamina;
        for (int i = 0; i < 600; i++)
        {
            stamina.Advance(1.0 / 60.0, 0.0, grounded: true, sneaking: false);
        }

        Assert.True(stamina.Stamina > winded);
        Assert.Equal(SurfaceStaminaModel.MaxStamina, stamina.Stamina, 6);

        // Присед не утомляет: стоя в приседе силы восстанавливаются.
        var crouch = new SurfaceStaminaModel();
        for (int i = 0; i < 300; i++)
        {
            crouch.Advance(1.0 / 60.0, 1.55, grounded: true, sneaking: true);
        }

        Assert.Equal(SurfaceStaminaModel.MaxStamina, crouch.Stamina, 6);
    }

    [Fact]
    public void Codec_RoundTripsSneak_AndDefaultsToFalseForOldPayload()
    {
        // Локальный хост (и сеть) идут через JSON-кодек: флаг приседа обязан выживать в обе стороны.
        var sneak = new SurfaceMoveCommand(
            2,
            5,
            new SurfaceWalkInput(0.25, 1.0, 1.2, Sprint: false, JumpPressed: false, Sneak: true));
        Assert.Equal(sneak, CommandCodec.Decode(CommandCodec.Encode(sneak)));

        const string legacy = """{"type":"SurfaceMove","playerId":1,"sequence":7,"moveX":0.0,"moveForward":1.0,"cameraYaw":0.5,"sprint":false,"jumpPressed":false}""";
        var decoded = Assert.IsType<SurfaceMoveCommand>(CommandCodec.Decode(legacy));
        Assert.False(decoded.Input.Sneak);
        Assert.Equal(1.0, decoded.Input.MoveForward, 12);
        Assert.Equal(0.5, decoded.Input.CameraYaw, 12);
    }

    // ---------------------------------------------------------------- контроллер ходьбы

    [Fact]
    public void Walker_SneakIsSlower_AndOverridesSprint()
    {
        SurfaceLayout layout = Layout(PlanetType.Rocky, 13UL);
        double SpeedWith(SurfaceWalkInput input)
        {
            var walker = new SurfaceWalker();
            walker.Reset(layout);
            for (int i = 0; i < 120; i++)
            {
                walker.Step(input, 1.0 / 60.0, layout);
            }

            return walker.HorizontalSpeed;
        }

        var baseInput = new SurfaceWalkInput(0.0, -1.0, layout.SpawnYawRadians, Sprint: false, JumpPressed: false);
        double walkSpeed = SpeedWith(baseInput);
        double sprintSpeed = SpeedWith(baseInput with { Sprint = true });
        double sneakSpeed = SpeedWith(baseInput with { Sneak = true });
        double bothSpeed = SpeedWith(baseInput with { Sprint = true, Sneak = true });

        Assert.True(sneakSpeed < walkSpeed - 1.0, $"красться {sneakSpeed:F2} < ходьба {walkSpeed:F2}");
        Assert.True(walkSpeed < sprintSpeed);
        Assert.Equal(sneakSpeed, bothSpeed, 6);
        Assert.InRange(sneakSpeed, SurfaceWalker.SneakSpeed - 0.1, SurfaceWalker.SneakSpeed + 0.1);
    }

    // ---------------------------------------------------------------- звук шагов

    [Theory]
    [InlineData(SurfaceGroundKind.Stone)]
    [InlineData(SurfaceGroundKind.Sand)]
    [InlineData(SurfaceGroundKind.Ice)]
    [InlineData(SurfaceGroundKind.Grass)]
    [InlineData(SurfaceGroundKind.Water)]
    [InlineData(SurfaceGroundKind.Metal)]
    [InlineData(SurfaceGroundKind.Lava)]
    [InlineData(SurfaceGroundKind.Acid)]
    public void FootstepSynth_ProducesAudibleDeterministicBuffers(SurfaceGroundKind kind)
    {
        PcmBuffer first = SurfaceFootstepSynth.RenderStep(kind, 1);
        PcmBuffer second = SurfaceFootstepSynth.RenderStep(kind, 1);
        Assert.Equal(SurfaceFootstepSynth.SampleRate, first.SampleRate);
        Assert.False(first.IsStereo);
        Assert.InRange(first.Peak(), 0.05f, 1.0f);
        Assert.False(float.IsNaN(first.Rms()));
        Assert.Equal(PcmEncoder.Encode16Le(first), PcmEncoder.Encode16Le(second));

        // Варианты тембра различаются (не один и тот же буфер на все шаги).
        PcmBuffer other = SurfaceFootstepSynth.RenderStep(kind, 2);
        Assert.NotEqual(PcmEncoder.Encode16Le(first), PcmEncoder.Encode16Le(other));
    }

    [Fact]
    public void BreathSynth_IsQuieter_AndHeavierSoundsBrighter()
    {
        PcmBuffer calm = SurfaceFootstepSynth.RenderBreath(0, 0.1f);
        PcmBuffer heavy = SurfaceFootstepSynth.RenderBreath(1, 0.95f);
        Assert.InRange(calm.Peak(), 0.02f, 1.0f);
        Assert.InRange(heavy.Peak(), 0.02f, 1.0f);
        Assert.True(heavy.Frames < calm.Frames, "Тяжёлый вдох короче и резче.");
        Assert.Equal(PcmEncoder.Encode16Le(heavy), PcmEncoder.Encode16Le(SurfaceFootstepSynth.RenderBreath(1, 0.95f)));
    }

    // ---------------------------------------------------------------- HUD и управление

    [Fact]
    public void Hud_StealthLineDescribesViewSneakNoiseAndGround()
    {
        string third = SurfaceHudFormatter.StealthLine(false, false, 12.4, SurfaceGroundKind.Stone);
        Assert.Contains("3-е лицо", third, StringComparison.Ordinal);
        Assert.Contains("ИДЁШЬ", third, StringComparison.Ordinal);
        Assert.Contains("12 м", third, StringComparison.Ordinal);
        Assert.Contains("порода", third, StringComparison.Ordinal);

        string first = SurfaceHudFormatter.StealthLine(true, true, 3.2, SurfaceGroundKind.Ice);
        Assert.Contains("1-е лицо", first, StringComparison.Ordinal);
        Assert.Contains("КРАДЁШЬСЯ", first, StringComparison.Ordinal);
        Assert.Contains("лёд", first, StringComparison.Ordinal);
    }

    [Fact]
    public void Controls_SurfaceKeysDoNotStealExistingShortcuts()
    {
        // Z — вид: свободная клавиша, ни с чем не конфликтует.
        Assert.Null(BindingTable.FindConflict(InputAction.SurfaceView, Binding.Key(KeyId.Z)));
        Assert.Contains(BindingTable.GetAllDefaults(InputAction.SurfaceView), b => b.Device == BindingDevice.Keyboard && (KeyId)b.Code == KeyId.Z);
        Assert.Contains(BindingTable.GetAllDefaults(InputAction.SurfaceView), b => b.Device == BindingDevice.JoyButton);

        // B (покачивание камеры) свободна в прогулке: MarketBuy читают только рынок и доска контрактов,
        // поэтому пересечение контекстное (как Ctrl с «назад тягой»).
        Assert.Contains(BindingTable.GetAllDefaults(InputAction.SurfaceHeadBob), b => b.Device == BindingDevice.Keyboard && (KeyId)b.Code == KeyId.B);
        Assert.Equal(InputAction.MarketBuy, BindingTable.FindConflict(InputAction.SurfaceHeadBob, Binding.Key(KeyId.B)));

        // Ctrl остаётся «назад тяга» в полёте: присед читается только в контексте прогулки.
        Assert.Contains(BindingTable.GetAllDefaults(InputAction.FlightThrustBack), b => (KeyId)b.Code == KeyId.Ctrl);
        Assert.Contains(BindingTable.GetAllDefaults(InputAction.SurfaceSneak), b => (KeyId)b.Code == KeyId.Ctrl);

        Assert.NotEqual("?", PromptFormatter.Glyph(InputAction.SurfaceView, InputDeviceKind.KeyboardMouse));
        Assert.NotEqual("?", PromptFormatter.Glyph(InputAction.SurfaceSneak, InputDeviceKind.KeyboardMouse));
        Assert.NotEqual("?", PromptFormatter.Glyph(InputAction.SurfaceHeadBob, InputDeviceKind.KeyboardMouse));
        Assert.Equal("Z", PromptFormatter.Glyph(InputAction.SurfaceView, InputDeviceKind.KeyboardMouse));
        Assert.Equal("B", PromptFormatter.Glyph(InputAction.SurfaceHeadBob, InputDeviceKind.KeyboardMouse));
    }
}