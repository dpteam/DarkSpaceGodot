using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты реального полёта в атмосфере (Phase 1B): непрерывность фаз и состояния без разрывов и
/// телепортов, детерминизм, посадка/второй круг/взлёт, LOD земли, представление и HUD.
/// </summary>
public sealed class AtmosphericFlightTests
{
    private const double Dt = AtmosphericFlightModel.FixedStepSeconds;

    private static PlanetData Planet(PlanetType type = PlanetType.Oceanic, double gravity = 1.0, ulong seed = 4242UL)
        => new(
            "Пробная",
            type,
            gravity,
            "N2+O2",
            15.0,
            false,
            false,
            false,
            Array.Empty<string>(),
            string.Empty,
            seed);

    private static LandingSite Site(PlanetData planet)
    {
        Vector3D direction = SurfaceGeometry.DirectionFromLatLon(40.0, 30.0);
        return new LandingSite(
            40.0,
            30.0,
            90.0,
            direction,
            PlanetTerrain.ElevationKm(planet, direction),
            777UL,
            LandingSiteKind.OpenGround);
    }

    private static AtmosphericFlightSetup Setup(
        PlanetData? planet = null,
        double altitudeKm = 25.0,
        double verticalMps = 60.0,
        double horizontalMps = 90.0,
        ulong seed = 0x51EEDUL)
    {
        PlanetData body = planet ?? Planet();
        return new AtmosphericFlightSetup
        {
            Planet = body,
            Site = Site(body),
            Seed = seed,
            StartAltitudeKm = altitudeKm,
            StartVerticalSpeedMps = verticalMps,
            StartHorizontalSpeedMps = horizontalMps,
            StartHeadingDeg = 90.0,
        };
    }

    private static AtmosphericFlightControls Controls(double pitch = 0.0, double roll = 0.0, double throttle = 0.0)
        => new(pitch, 0.0, roll, throttle, 0.0);

    [Fact]
    public void Model_SameInputs_ProduceBitIdenticalStates()
    {
        AtmosphericFlightModel first = new(Setup());
        AtmosphericFlightModel second = new(Setup());

        for (int step = 0; step < 1500; step++)
        {
            AtmosphericFlightControls controls = ScriptedControls(step);
            first.Step(controls);
            second.Step(controls);
            AtmosphericFlightState a = first.State;
            AtmosphericFlightState b = second.State;
            Assert.Equal(a.TimeSeconds, b.TimeSeconds);
            Assert.Equal(a.Phase, b.Phase);
            Assert.Equal(a.PositionKm.X, b.PositionKm.X);
            Assert.Equal(a.PositionKm.Y, b.PositionKm.Y);
            Assert.Equal(a.PositionKm.Z, b.PositionKm.Z);
            Assert.Equal(a.SpeedMps, b.SpeedMps);
            Assert.Equal(a.AltitudeKm, b.AltitudeKm);
            Assert.Equal(a.HullTemperatureK, b.HullTemperatureK);
            Assert.Equal(a.HullIntegrity01, b.HullIntegrity01);
            Assert.Equal(a.PitchDeg, b.PitchDeg);
            Assert.Equal(a.BankDeg, b.BankDeg);
            Assert.Equal(a.Turbulence01, b.Turbulence01);
            Assert.Equal(a.BuffetRight, b.BuffetRight);
            Assert.Equal(a.Phase, b.Phase);
        }
    }

    [Fact]
    public void Advance_IsFrameRateIndependent()
    {
        AtmosphericFlightModel sixty = new(Setup());
        AtmosphericFlightModel thirty = new(Setup());
        for (int i = 0; i < 120; i++)
        {
            sixty.Advance(Controls(throttle: 0.4), 1.0 / 60.0);
        }

        for (int i = 0; i < 60; i++)
        {
            thirty.Advance(Controls(throttle: 0.4), 1.0 / 30.0);
        }

        AtmosphericFlightState a = sixty.State;
        AtmosphericFlightState b = thirty.State;
        Assert.Equal(a.Steps, b.Steps);
        AtmosphereTestKit.AssertClose(a.AltitudeKm, b.AltitudeKm, 1e-9);
        AtmosphereTestKit.AssertClose(a.SpeedMps, b.SpeedMps, 1e-9);
    }

    [Fact]
    public void Descent_IsContinuousWithoutJumpsOrTeleports()
    {
        AtmosphericFlightModel model = new(Setup());
        AtmosphericFlightState previous = model.State;
        double maxAltitudeJump = 0.0;
        double maxSpeedJump = 0.0;
        double maxPositionJumpKm = 0.0;
        bool everAirborne = false;

        for (int step = 0; step < 2400; step++)
        {
            model.Step(Controls(pitch: 0.15, throttle: 0.25));
            AtmosphericFlightState current = model.State;

            // Один фиксированный шаг не может изменить состояние больше, чем физика за этот шаг,
            // плюс разумный запас: телепорт/разрыв сразу вылетит за этот предел.
            double speedBound = (current.SpeedMps + 400.0) * Dt;
            double positionJump = (current.PositionKm - previous.PositionKm).Length;
            Assert.True(
                positionJump <= speedBound + 1e-6,
                $"Скачок позиции на шаге {step}: {positionJump} км при пределе {speedBound} км.");

            double speedJump = Math.Abs(current.SpeedMps - previous.SpeedMps);
            maxSpeedJump = Math.Max(maxSpeedJump, speedJump);
            Assert.True(speedJump <= 8.0, $"Скачок скорости на шаге {step}: {speedJump} м/с.");

            maxAltitudeJump = Math.Max(maxAltitudeJump, Math.Abs(current.AltitudeKm - previous.AltitudeKm));
            maxPositionJumpKm = Math.Max(maxPositionJumpKm, positionJump);
            everAirborne |= AtmosphericFlightPhases.IsAirborne(current.Phase);
            Assert.NotEqual(AtmosphericFlightPhase.Crashed, current.Phase);
            previous = current;
        }

        Assert.True(everAirborne);
        Assert.True(maxAltitudeJump < 0.5, $"Высота прыгала на {maxAltitudeJump} км за шаг.");
        Assert.True(maxPositionJumpKm < 1.0);
        Assert.True(maxSpeedJump > 0.0);
    }

    [Fact]
    public void GentleApproach_TouchesDownOnGroundWithoutDestroyingHull()
    {
        AtmosphericFlightModel model = new(Setup(altitudeKm: 0.35, verticalMps: 8.0, horizontalMps: 30.0));

        // Сценарий игрока: нос вверх (вектор тяги вверх), сначала гасим снижение, потом мягко садимся.
        for (int step = 0; step < 120 * 4; step++)
        {
            model.Step(Controls(pitch: 1.0, throttle: 0.9));
        }

        for (int step = 0; step < 120 * 90 && !model.State.OnGround; step++)
        {
            AtmosphericFlightState state = model.State;
            double throttle = state.VerticalSpeedMps > 1.0 ? 0.82 : 0.6;
            model.Step(Controls(pitch: 1.0, throttle: throttle));
        }

        AtmosphericFlightState landed = model.State;
        Assert.True(landed.OnGround, "Корабль не коснулся грунта.");
        Assert.False(landed.IsDestroyed);
        Assert.True(landed.AltitudeKm <= 0.002, $"Высота после касания {landed.AltitudeKm} км.");
        Assert.True(landed.TouchdownSpeedMps <= 32.0);
        Assert.True(
            landed.Phase is AtmosphericFlightPhase.Touchdown or AtmosphericFlightPhase.Landed,
            $"Фаза после касания: {landed.Phase}.");
    }

    [Fact]
    public void HardImpact_DestroysHull()
    {
        AtmosphericFlightModel model = new(Setup(altitudeKm: 0.2, verticalMps: 400.0, horizontalMps: 0.0));
        for (int step = 0; step < 120 * 10 && !model.State.IsDestroyed; step++)
        {
            model.Step(AtmosphericFlightControls.Neutral);
        }

        AtmosphericFlightState state = model.State;
        Assert.True(state.IsDestroyed);
        Assert.Equal(AtmosphericFlightPhase.Crashed, state.Phase);
        Assert.True(state.TouchdownSpeedMps > 32.0);
    }

    [Fact]
    public void GoAround_ClimbsBackContinuouslyAndEnds()
    {
        AtmosphericFlightModel model = new(Setup(altitudeKm: 1.5, verticalMps: 40.0, horizontalMps: 80.0));
        for (int step = 0; step < 120 * 3; step++)
        {
            model.Step(AtmosphericFlightControls.Neutral);
        }

        double startAltitude = model.State.AltitudeKm;
        Assert.True(model.RequestGoAround(2.0));
        Assert.True(model.IsGoAround);

        AtmosphericFlightState previous = model.State;
        double maxJump = 0.0;
        double best = previous.AltitudeKm;
        bool climbed = false;
        for (int step = 0; step < 120 * 120; step++)
        {
            model.Step(Controls(throttle: 0.9));
            AtmosphericFlightState current = model.State;
            maxJump = Math.Max(maxJump, Math.Abs(current.AltitudeKm - previous.AltitudeKm));
            if (current.AltitudeKm > previous.AltitudeKm + 1e-9)
            {
                climbed = true;
            }

            best = Math.Max(best, current.AltitudeKm);
            previous = current;
            if (!current.IsGoAround && current.AltitudeKm >= 2.0)
            {
                break;
            }
        }

        AtmosphericFlightState end = model.State;
        string trace = $"шагов={model.Steps}, высота={end.AltitudeKm:0.000} км, Vв={end.VerticalSpeedMps:0.0} м/с, "
            + $"фаза={end.Phase}, destroyed={end.IsDestroyed}, max={best:0.000}, start={startAltitude:0.000}, "
            + $"pitch={end.PitchDeg:0.0}, скорость={end.SpeedMps:0.0}";
        Assert.False(end.IsGoAround, "Второй круг не завершился сам. " + trace);
        Assert.True(climbed, "Второй круг не набрал высоту.");
        Assert.True(best >= 2.0, $"Максимальная высота второго круга {best} км.");
        Assert.True(end.AltitudeKm > startAltitude);
        Assert.True(maxJump < 0.5, $"Высота прыгала на {maxJump} км.");
        Assert.NotEqual(AtmosphericFlightPhase.Crashed, end.Phase);
    }

    [Fact]
    public void Takeoff_FromGround_LiftsOffAndClimbs()
    {
        AtmosphericFlightModel model = new(Setup(altitudeKm: 0.02, verticalMps: 0.0, horizontalMps: 0.0));

        // Сначала корабль оседает на грунт.
        for (int step = 0; step < 120 * 3; step++)
        {
            model.Step(AtmosphericFlightControls.Neutral);
        }

        Assert.True(model.State.OnGround);
        Assert.True(AtmosphericFlightPhases.IsGrounded(model.State.Phase));

        double startAltitude = model.State.AltitudeKm;
        // Отрыв: нос вверх (1.6 с) и полная тяга; дальше ручку тангажа отпускаем.
        for (int step = 0; step < 120 * 2; step++)
        {
            model.Step(Controls(pitch: 1.0, throttle: 1.0));
        }

        for (int step = 0; step < 120 * 20; step++)
        {
            model.Step(Controls(throttle: 1.0));
        }

        AtmosphericFlightState state = model.State;
        Assert.False(state.OnGround, "Корабль не оторвался от поверхности.");
        Assert.True(state.AltitudeKm > startAltitude + 0.05, $"Высота после взлёта {state.AltitudeKm} км.");
        Assert.True(state.VerticalSpeedMps < 0.0, "Корабль не набирает высоту.");
        Assert.NotEqual(AtmosphericFlightPhase.Crashed, state.Phase);
    }

    [Fact]
    public void AirlessWorld_HasNoDragNoHeatAndFreeFalls()
    {
        AtmosphereProfile vacuum = AtmosphereProfile.DefaultFor(PlanetType.Rocky) with
        {
            HasAtmosphere = false,
            SurfacePressureKPa = 0.0,
            SurfaceDensityKgM3 = 0.0,
            TopAltitudeKm = 0.0,
            CompositionCode = string.Empty,
        };
        var setup = Setup() with { Atmosphere = vacuum };
        AtmosphericFlightModel model = new(setup);
        for (int step = 0; step < 120 * 5; step++)
        {
            model.Step(AtmosphericFlightControls.Neutral);
        }

        AtmosphericFlightState state = model.State;
        Assert.False(state.InAtmosphere);
        Assert.Equal(0.0, state.DensityKgM3);
        Assert.Equal(0.0, state.HeatFluxWPerM2);
        Assert.Equal(0.0, state.Turbulence01);
        Assert.True(state.SpeedMps > 60.0, "В вакууме нет свободного падения.");
        Assert.True(state.VerticalSpeedMps > 60.0);
    }

    [Fact]
    public void TerrainLod_TightensAndDetailsGroundOnApproach()
    {
        AtmosphericFlightModel high = new(Setup(altitudeKm: 30.0, verticalMps: 0.0, horizontalMps: 0.0));
        AtmosphericFlightModel low = new(Setup(altitudeKm: 0.4, verticalMps: 0.0, horizontalMps: 0.0));

        AtmosphericFlightState highState = high.State;
        AtmosphericFlightState lowState = low.State;
        Assert.True(highState.TerrainVisibleRadiusKm > lowState.TerrainVisibleRadiusKm);
        Assert.True(lowState.TerrainDetail01 > highState.TerrainDetail01);
        Assert.True(lowState.TerrainLodBand <= highState.TerrainLodBand);
        Assert.True(lowState.TerrainChunkCount >= 1);
        Assert.InRange(lowState.TerrainDetail01, 0.0, 1.0);
    }

    [Fact]
    public void Presentation_CameraIsConservativeAndFogTracksAltitude()
    {
        AtmosphericFlightModel model = new(Setup());
        double previousVisual = double.MaxValue;
        double previousBlend = -1.0;
        int steps = 0;
        // Свободное снижение (без ввода) до малой высоты: камера и дымка должны идти за высотой.
        while (model.State.AltitudeKm > 0.8 && steps < 120 * 180)
        {
            model.Step(AtmosphericFlightControls.Neutral);
            steps++;
            AtmosphericFlightState state = model.State;
            AtmosphericFlightFrame frame = AtmosphericFlightPresentation.Evaluate(state);

            Assert.InRange(frame.Camera.Forward.Length, 0.999, 1.001);
            Assert.True(double.IsFinite(frame.Camera.Position.X));
            Assert.True(double.IsFinite(frame.Camera.Position.Y));
            Assert.True(double.IsFinite(frame.Camera.Position.Z));
            Assert.InRange(frame.Transition.AtmosphereBlend01, 0.0, 1.0);
            Assert.True(frame.Transition.SurfaceVisible);
            Assert.False(frame.Transition.InputLocked);
            Assert.InRange(frame.RollRadians, -Math.PI, Math.PI);
            Assert.True(frame.PlasmaGlow01 >= 0.0 && frame.PlasmaGlow01 <= 1.0);
            Assert.True(frame.HeatTint01 >= 0.0 && frame.HeatTint01 <= 1.0);
            Assert.True(frame.VisualAltitudeMeters <= previousVisual + 1e-9);
            previousVisual = frame.VisualAltitudeMeters;

            // Небо становится «космическим» только с высотой: доля атмосферы не скачет.
            if (previousBlend >= 0.0)
            {
                Assert.True(Math.Abs(frame.Transition.AtmosphereBlend01 - previousBlend) < 0.02);
            }

            previousBlend = frame.Transition.AtmosphereBlend01;
        }

        Assert.True(model.State.AltitudeKm <= 0.8, "Модель не снизилась до малой высоты.");
        Assert.True(previousVisual < 500.0, $"Камера не опустилась к площадке: {previousVisual} м.");
    }

    [Fact]
    public void Presentation_VisualAltitudeIsMonotoneAndReachesCockpit()
    {
        Assert.Equal(0.0, AtmosphericFlightPresentation.VisualAltitudeMeters(0.0), 9);
        double previous = -1.0;
        for (double altitude = 0.0; altitude <= 40.0; altitude += 0.25)
        {
            double visual = AtmosphericFlightPresentation.VisualAltitudeMeters(altitude);
            Assert.True(visual >= previous);
            Assert.InRange(visual, 0.0, 1000.0);
            previous = visual;
        }

        Assert.True(previous > 700.0, "Верхняя точка захода не поднята.");
    }

    [Fact]
    public void HudFormatter_ReportsPhaseHeatAndWarning()
    {
        AtmosphericFlightModel model = new(Setup());
        model.Step(Controls());
        AtmosphericFlightHudLines lines = AtmosphericFlightHudFormatter.Create(model.State);

        Assert.Contains("ФАЗА:", lines.PhaseLine, StringComparison.Ordinal);
        Assert.Contains(AtmosphericFlightPhases.Describe(model.State.Phase), lines.PhaseLine, StringComparison.Ordinal);
        Assert.Contains("ВЫС", lines.AltitudeLine, StringComparison.Ordinal);
        Assert.Contains("ОБШИВКА", lines.HeatLine, StringComparison.Ordinal);
        Assert.Contains("ПЛОЩАДКА", lines.SiteLine, StringComparison.Ordinal);
        Assert.Contains("ТЯГА", lines.HintLine, StringComparison.Ordinal);
        Assert.Contains("КОРПУС РАЗРУШЕН", AtmosphericFlightHudFormatter.Warning(
            new AtmosphericFlightState { Phase = AtmosphericFlightPhase.Crashed }), StringComparison.Ordinal);
        Assert.Contains("ПЕРЕГРЕВ", AtmosphericFlightHudFormatter.Warning(
            new AtmosphericFlightState { IsOverheated = true }), StringComparison.Ordinal);
        Assert.Equal(string.Empty, AtmosphericFlightHudFormatter.Warning(new AtmosphericFlightState
        {
            Phase = AtmosphericFlightPhase.Descent,
        }));
    }

    [Fact]
    public void Setup_ValidatesInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new AtmosphericFlightModel(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AtmosphericFlightModel(Setup(altitudeKm: -1.0)));
        // Радиус ≤ 0 (и NaN) — это «взять радиус из ScaleModelV2», а не ошибка: так модель не
        // зависит от того, передал ли вызывающий радиус явно.
        AtmosphericFlightModel fallback = new(Setup() with { PlanetRadiusKm = 0.0 });
        Assert.True(fallback.PlanetRadiusKm > 0.0);
    }

    [Fact]
    public void Controls_SignsMatchLabels()
    {
        AtmosphericFlightModel model = new(Setup(altitudeKm: 5.0, verticalMps: 0.0, horizontalMps: 150.0));
        double pitchStart = model.State.PitchDeg;
        for (int step = 0; step < 120 / 2; step++)
        {
            model.Step(Controls(pitch: 1.0));
        }

        Assert.True(model.State.PitchDeg > pitchStart + 5.0, "Тангаж +1 не поднимает нос.");
        double bankStart = model.State.BankDeg;
        for (int step = 0; step < 120 / 2; step++)
        {
            model.Step(Controls(roll: 1.0));
        }

        Assert.True(
            model.State.BankDeg > bankStart + 5.0,
            $"Крен +1 не даёт правый крен (было {bankStart:0.0}, стало {model.State.BankDeg:0.0}).");
        AtmosphericFlightFrame frame = AtmosphericFlightPresentation.Evaluate(model.State);
        Assert.True(
            Math.Sign(frame.RollRadians) == -Math.Sign(model.State.BankDeg),
            "Крен камеры должен быть противоположен знаку крена корабля (горизонт уходит против часовой).");
    }

    [Fact]
    public void Model_NeverReportsNonFiniteState()
    {
        AtmosphericFlightModel model = new(Setup(altitudeKm: 25.0, verticalMps: 200.0, horizontalMps: 400.0));
        for (int step = 0; step < 3600; step++)
        {
            model.Step(ScriptedControls(step));
            AtmosphericFlightState state = model.State;
            Assert.True(double.IsFinite(state.AltitudeKm));
            Assert.True(double.IsFinite(state.SpeedMps));
            Assert.True(double.IsFinite(state.SpeedKmPerSec));
            Assert.True(double.IsFinite(state.PitchDeg));
            Assert.True(double.IsFinite(state.BankDeg));
            Assert.True(double.IsFinite(state.HeadingDeg));
            Assert.True(double.IsFinite(state.HullTemperatureK));
            Assert.InRange(state.HeadingDeg, 0.0, 360.0);
            Assert.InRange(state.HullIntegrity01, 0.0, 1.0);
        }
    }

    /// <summary>Детерминированный «ввод игрока» по номеру шага: используется в тестах вместо ГПСЧ.</summary>
    private static AtmosphericFlightControls ScriptedControls(int step)
    {
        double phase = step / 120.0;
        double pitch = Math.Sin(phase * 0.7) * 0.35;
        double roll = Math.Cos(phase * 0.45) * 0.2;
        double throttle = 0.35 + (0.15 * Math.Sin(phase * 0.31));
        return new AtmosphericFlightControls(pitch, 0.0, roll, throttle, 0.0);
    }
}