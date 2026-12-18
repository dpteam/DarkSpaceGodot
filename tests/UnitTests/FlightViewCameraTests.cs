using System;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Cameras;
using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Вид корабля в полёте (issue #3): переключение кабина/снаружи, плавный переход камеры,
/// геометрия внешнего вида по полосам масштаба, сохранение выбора и бинды.
/// </summary>
public sealed class FlightViewCameraModelTests
{
    [Fact]
    public void DefaultMode_IsCockpit_AndSnapPutsCameraInside()
    {
        var model = new FlightViewCameraModel();

        Assert.Equal(FlightViewMode.Cockpit, model.Mode);
        Assert.Equal(0.0, model.Blend01);

        model.SnapToMode();
        Assert.Equal(0.0, model.Blend01);
        Assert.True(model.Pose(1.0).IsCockpit);
        Assert.False(model.Pose(1.0).ShowHull);
    }

    [Fact]
    public void Toggle_SwitchesBothWays_AndSetModeRejectsNoOp()
    {
        var model = new FlightViewCameraModel();

        Assert.True(model.Toggle());
        Assert.Equal(FlightViewMode.External, model.Mode);
        Assert.True(model.Toggle());
        Assert.Equal(FlightViewMode.Cockpit, model.Mode);

        Assert.False(model.SetMode(FlightViewMode.Cockpit));
        Assert.True(model.SetMode(FlightViewMode.External));
        Assert.False(model.SetMode(FlightViewMode.External));
        Assert.False(model.SetMode((FlightViewMode)99));
        Assert.Equal(FlightViewMode.External, model.Mode);
    }

    [Fact]
    public void Transition_IsMonotonic_AndReachesTargetInDuration()
    {
        var model = new FlightViewCameraModel();
        model.SetMode(FlightViewMode.External);

        double previous = model.Blend01;
        int steps = (int)Math.Ceiling(FlightViewCameraModel.TransitionSeconds / (1.0 / 60.0)) + 1;
        for (int i = 0; i < steps; i++)
        {
            model.Advance(1.0 / 60.0);
            Assert.True(model.Blend01 >= previous, "переход наружу не должен откатываться");
            Assert.True(model.Blend01 - previous <= (1.0 / 60.0) / FlightViewCameraModel.TransitionSeconds + 1e-12);
            previous = model.Blend01;
        }

        Assert.Equal(1.0, model.Blend01);

        model.SetMode(FlightViewMode.Cockpit);
        for (int i = 0; i < steps; i++)
        {
            model.Advance(1.0 / 60.0);
        }

        Assert.Equal(0.0, model.Blend01);
    }

    [Fact]
    public void Transition_IsDeterministicForSameStepSequence()
    {
        var first = new FlightViewCameraModel();
        var second = new FlightViewCameraModel();
        first.SetMode(FlightViewMode.External);
        second.SetMode(FlightViewMode.External);

        var steps = new[] { 1.0 / 60.0, 1.0 / 30.0, 0.004, 1.0 / 120.0, 0.02 };
        foreach (double step in steps)
        {
            first.Advance(step);
            second.Advance(step);
            Assert.Equal(first.Blend01, second.Blend01);
        }
    }

    [Fact]
    public void Advance_IgnoresNonPositiveAndNonFiniteSteps()
    {
        var model = new FlightViewCameraModel();
        model.SetMode(FlightViewMode.External);

        model.Advance(0.0);
        model.Advance(-1.0);
        model.Advance(double.NaN);
        model.Advance(double.PositiveInfinity);
        Assert.Equal(0.0, model.Blend01);
    }

    [Fact]
    public void Advance_ClampsHugeStepToConfiguredMaximum()
    {
        var model = new FlightViewCameraModel();
        model.SetMode(FlightViewMode.External);

        model.Advance(10.0);

        double maxBlend = FlightViewCameraModel.MaxTransitionStepSeconds / FlightViewCameraModel.TransitionSeconds;
        Assert.True(model.Blend01 <= maxBlend + 1e-12);
    }

    [Fact]
    public void SnapToMode_PlacesCameraInstantly()
    {
        var model = new FlightViewCameraModel();
        model.SetMode(FlightViewMode.External);
        model.SnapToMode();

        Assert.Equal(1.0, model.Blend01);
        FlightViewPose pose = model.Pose(100.0);
        Assert.True(pose.ShowHull);
        Assert.False(pose.IsCockpit);
    }

    [Fact]
    public void ExternalPose_MovesBackAndUp_TiltsDown_AndAddsFov()
    {
        var model = new FlightViewCameraModel();
        model.SetMode(FlightViewMode.External);
        model.SnapToMode();
        const double distance = 40.0;

        FlightViewPose pose = model.Pose(distance);

        Assert.Equal(1.0, pose.Blend01, 9);
        Assert.Equal(distance * Math.Cos(FlightViewCameraModel.ExternalElevationRadians), pose.BackOffsetUnits, 9);
        Assert.Equal(distance * Math.Sin(FlightViewCameraModel.ExternalElevationRadians), pose.UpOffsetUnits, 9);
        Assert.Equal(-FlightViewCameraModel.ExternalElevationRadians, pose.LookPitchRadians, 9);
        Assert.Equal(FlightViewCameraModel.ExternalFovKickDegrees, pose.FovKickDegrees, 9);
        Assert.True(pose.ShowHull);
    }

    [Fact]
    public void Pose_BlendsSmoothly_BetweenCockpitAndExternal()
    {
        var model = new FlightViewCameraModel();
        model.SetMode(FlightViewMode.External);
        FlightViewPose cockpit = model.Pose(40.0);
        Assert.Equal(0.0, cockpit.Blend01);
        Assert.Equal(0.0, cockpit.BackOffsetUnits);

        // Половина перехода: сглаженная доля 0.5, смещения и наклон — ровно половина внешних.
        model.Advance(FlightViewCameraModel.MaxTransitionStepSeconds);
        model.Advance((FlightViewCameraModel.TransitionSeconds * 0.5) - FlightViewCameraModel.MaxTransitionStepSeconds);
        FlightViewPose middle = model.Pose(40.0);
        Assert.Equal(0.5, middle.Blend01, 9);
        Assert.Equal(20.0 * Math.Cos(FlightViewCameraModel.ExternalElevationRadians), middle.BackOffsetUnits, 9);
        Assert.Equal(-FlightViewCameraModel.ExternalElevationRadians * 0.5, middle.LookPitchRadians, 9);
        Assert.False(middle.ShowHull);

        model.SnapToMode();
        Assert.True(model.Pose(40.0).ShowHull);
    }

    [Fact]
    public void ExternalDistance_PrefersPhysicalLength_AndRespectsNearFloor()
    {
        // P-полоса: корпус 20 м = 0.02 км, near 0.001 км — физическая дистанция больше.
        Assert.Equal(
            0.02 * FlightViewCameraModel.ExternalDistanceShipLengths,
            FlightViewCameraModel.ExternalDistance(0.02, 0.001),
            12);

        // O-полоса: корпус микроскопический, камера уходит минимум на две ближние плоскости.
        double orbit = FlightViewCameraModel.ExternalDistance(1.3e-7, 0.01);
        Assert.Equal(0.02, orbit, 12);
        Assert.True(orbit > 1.3e-7 * FlightViewCameraModel.ExternalDistanceShipLengths);

        Assert.Equal(0.0, FlightViewCameraModel.ExternalDistance(-1.0, 0.0), 12);
    }

    [Fact]
    public void HullScale_KeepsPhysicalSize_WhenModelIsAlreadyReadable()
    {
        const double physical = 0.0043;
        double scale = FlightViewCameraModel.HullScale(0.1, physical, 4.7);

        Assert.Equal(physical, scale, 12);
    }

    [Fact]
    public void HullScale_GrowsModelToMinimumAngularSize()
    {
        const double distance = 100.0;
        const double modelLength = 4.7;
        double scale = FlightViewCameraModel.HullScale(distance, 1e-9, modelLength);

        double scaledLength = scale * modelLength;
        double angularDegrees = 2.0 * Math.Atan(scaledLength / (2.0 * distance)) * (180.0 / Math.PI);
        Assert.Equal(FlightViewCameraModel.ExternalMinAngularDegrees, angularDegrees, 6);
    }

    [Fact]
    public void HullScale_HandlesDegenerateInput()
    {
        Assert.Equal(0.0, FlightViewCameraModel.HullScale(0.0, 0.0, 4.7), 12);
        Assert.Equal(0.25, FlightViewCameraModel.HullScale(double.NaN, 0.25, 4.7), 12);
        Assert.Equal(0.25, FlightViewCameraModel.HullScale(10.0, 0.25, 0.0), 12);
    }

    [Fact]
    public void WorldScale_KeepsShipReadableInEveryBand()
    {
        // Длина корпуса и модель — те же константы, что использует вид полёта.
        double physical = 0.0042553;
        foreach (double near in new[] { 0.005, 0.2, 20.0, 1.0e-4, 0.01 })
        {
            double distance = FlightViewCameraModel.ExternalDistance(0.02, near);
            double scale = FlightViewCameraModel.HullScale(distance, physical, 4.7);
            double angular = 2.0 * Math.Atan((scale * 4.7) / (2.0 * distance)) * (180.0 / Math.PI);
            Assert.True(
                angular >= FlightViewCameraModel.ExternalMinAngularDegrees - 1e-6,
                $"near={near}: корабль снаружи должен читаться, угол {angular}°");
            Assert.True(distance >= near * FlightViewCameraModel.ExternalMinDistanceNearFactor - 1e-12);
        }
    }
}

/// <summary>Сохранение выбора вида корабля в настройках управления (settings.json).</summary>
public sealed class FlightViewSettingsTests
{
    [Fact]
    public void Defaults_CloneAndReset_TrackFlightView()
    {
        var settings = new ControlsSettings();
        Assert.Equal(FlightViewMode.Cockpit, settings.FlightView);

        settings.FlightView = FlightViewMode.External;
        ControlsSettings clone = settings.Clone();
        Assert.Equal(FlightViewMode.External, clone.FlightView);

        clone.FlightView = FlightViewMode.Cockpit;
        Assert.Equal(FlightViewMode.External, settings.FlightView);

        clone.FlightView = FlightViewMode.External;
        clone.ResetToDefaults();
        Assert.Equal(FlightViewMode.Cockpit, clone.FlightView);
    }

    [Fact]
    public void Normalize_ReplacesUnknownViewWithCockpit()
    {
        var settings = new ControlsSettings { FlightView = (FlightViewMode)42 };

        settings.Normalize();

        Assert.Equal(FlightViewMode.Cockpit, settings.FlightView);
    }

    [Fact]
    public void JsonRoundTrip_KeepsChosenView()
    {
        var settings = new GameSettings();
        settings.Controls.FlightView = FlightViewMode.External;

        string json = settings.ToJson();
        Assert.Contains("\"flightView\": 1", json);

        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
        Assert.Equal(FlightViewMode.External, parsed.Controls.FlightView);
    }

    [Fact]
    public void OldSettingsWithoutView_FallBackToCockpit()
    {
        const string oldJson = "{\"controls\": {\"mouseSensitivity\": 1.25}}";

        Assert.True(GameSettings.TryFromJson(oldJson, out GameSettings parsed));
        Assert.Equal(FlightViewMode.Cockpit, parsed.Controls.FlightView);
    }

    [Fact]
    public void BrokenViewValue_IsNormalizedToCockpit()
    {
        const string broken = "{\"controls\": {\"flightView\": 7}}";

        Assert.True(GameSettings.TryFromJson(broken, out GameSettings parsed));
        Assert.Equal(FlightViewMode.Cockpit, parsed.Controls.FlightView);
    }
}

/// <summary>Бинды, контексты и подсказки вида корабля.</summary>
public sealed class FlightViewBindingTests
{
    [Fact]
    public void ActionName_IsSnakeCase_AndParsesBack()
    {
        Assert.Equal("flight_view", InputAction.FlightView.ToActionName());
        Assert.True(InputActionNames.TryParseActionName("flight_view", out InputAction parsed));
        Assert.Equal(InputAction.FlightView, parsed);
        Assert.False(string.IsNullOrWhiteSpace(PromptFormatter.ActionName(InputAction.FlightView)));
    }

    [Fact]
    public void KeyboardBinding_IsZ_AndTableValidates()
    {
        Assert.Empty(BindingTable.Validate());
        Assert.Contains(
            BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.FlightView),
            binding => binding.Device == BindingDevice.Keyboard && (KeyId)binding.Code == KeyId.Z && binding.IsPhysical);
    }

    [Fact]
    public void PadBinding_DoesNotStealChatOrPing()
    {
        var pad = BindingTable.GetDeviceDefaults(InputDeviceKind.GamepadXbox, InputAction.FlightView);

        Assert.Contains(pad, binding => binding.Device == BindingDevice.JoyButton && (JoyButtonId)binding.Code == JoyButtonId.Misc1);
        Assert.DoesNotContain(pad, binding => binding.Device == BindingDevice.JoyButton
            && (JoyButtonId)binding.Code is JoyButtonId.RightStick or JoyButtonId.Guide);

        // Чат и пинг остаются на своих кнопках: вид корабля их не отнимает.
        Assert.Contains(
            BindingTable.GetDeviceDefaults(InputDeviceKind.GamepadXbox, InputAction.FlightChat),
            binding => (JoyButtonId)binding.Code == JoyButtonId.RightStick);
        Assert.Contains(
            BindingTable.GetDeviceDefaults(InputDeviceKind.GamepadXbox, InputAction.FlightPing),
            binding => (JoyButtonId)binding.Code == JoyButtonId.Guide);
    }

    [Fact]
    public void Contexts_AllowViewInFlightOnly()
    {
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.FlightView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Menu, InputAction.FlightView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.FlightView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.FlightView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.FlightLanding, InputAction.FlightView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.FlightModal, InputAction.FlightView));
    }

    [Fact]
    public void Prompts_UseKeyboardZ_AndDedicatedPadButton()
    {
        Assert.Equal("Z", PromptFormatter.Glyph(InputAction.FlightView, InputDeviceKind.KeyboardMouse));
        Assert.Equal("[Z]", PromptFormatter.Prompt(InputAction.FlightView, InputDeviceKind.KeyboardMouse));

        string xbox = PromptFormatter.Glyph(InputAction.FlightView, InputDeviceKind.GamepadXbox);
        string ps = PromptFormatter.Glyph(InputAction.FlightView, InputDeviceKind.GamepadPlayStation);
        Assert.NotEqual("?", xbox);
        Assert.NotEqual("?", ps);
        Assert.NotEqual("R3", xbox);
        Assert.NotEqual("R3", ps);
    }

    [Fact]
    public void PromptTemplate_SubstitutesShipViewToken()
    {
        string formatted = PromptFormatter.Format(
            "вид: {ship_view}",
            InputDeviceKind.KeyboardMouse);

        Assert.Contains("Z", formatted);
        Assert.DoesNotContain("{ship_view}", formatted);
    }

    [Fact]
    public void FindConflict_IsContextAware_ForSharedZ()
    {
        // Z общий, но контексты не пересекаются: переназначение не должно ругаться.
        Assert.Null(BindingTable.FindConflict(InputAction.FlightView, Binding.Key(KeyId.Z)));
        Assert.Null(BindingTable.FindConflict(InputAction.SurfaceView, Binding.Key(KeyId.Z)));

        // А реальное пересечение в одном контексте по-прежнему находится.
        Assert.Equal(
            InputAction.FlightSupercruise,
            BindingTable.FindConflict(InputAction.FlightCascade, Binding.Key(KeyId.X)));
    }

    [Fact]
    public void SurfaceView_StillOwnsZOnTheGround()
    {
        // Z общий для двух контекстов: на поверхности — вид прогулки, в полёте — вид корабля.
        Assert.Contains(
            BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.SurfaceView),
            binding => (KeyId)binding.Code == KeyId.Z);
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.SurfaceView));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.SurfaceView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.SurfaceView));
    }
}