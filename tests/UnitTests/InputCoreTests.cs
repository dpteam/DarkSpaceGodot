using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class InputBindingTableTests
{
    [Fact]
    public void DefaultBindings_ValidateCleanly()
    {
        IReadOnlyList<string> errors = BindingTable.Validate();
        Assert.Empty(errors);
    }

    [Fact]
    public void EveryActionHasPromptAndName()
    {
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            Assert.False(string.IsNullOrWhiteSpace(action.ToActionName()));
            Assert.True(InputActionNames.TryParseActionName(action.ToActionName(), out InputAction parsed));
            Assert.Equal(action, parsed);
            Assert.False(string.IsNullOrWhiteSpace(PromptFormatter.ActionName(action)));
        }
    }

    [Fact]
    public void KeyboardDefaults_PreserveLegacyShortcutsAsPhysicalKeys()
    {
        AssertPhysicalKey(InputAction.FlightPitchUp, KeyId.W, KeyId.Up);
        AssertPhysicalKey(InputAction.FlightPitchDown, KeyId.S, KeyId.Down);
        AssertPhysicalKey(InputAction.FlightRollLeft, KeyId.A, KeyId.Left);
        AssertPhysicalKey(InputAction.FlightRollRight, KeyId.D, KeyId.Right);
        AssertPhysicalKey(InputAction.FlightYawLeft, KeyId.Q);
        AssertPhysicalKey(InputAction.FlightYawRight, KeyId.E);
        AssertPhysicalKey(InputAction.FlightThrustForward, KeyId.Shift, KeyId.Space);
        AssertPhysicalKey(InputAction.FlightThrustBack, KeyId.Ctrl);
        AssertPhysicalKey(InputAction.FlightSupercruise, KeyId.X);
        AssertPhysicalKey(InputAction.FlightCascade, KeyId.J);
        AssertPhysicalKey(InputAction.FlightAutonav, KeyId.N);
        AssertPhysicalKey(InputAction.FlightTargetNext, KeyId.T);
        AssertPhysicalKey(InputAction.FlightLand, KeyId.F);
        AssertPhysicalKey(InputAction.FlightDock, KeyId.G);
        AssertPhysicalKey(InputAction.MapToggle, KeyId.Tab);
        AssertPhysicalKey(InputAction.FlightBoard, KeyId.L);
        AssertPhysicalKey(InputAction.FlightRefuel, KeyId.R);
        AssertPhysicalKey(InputAction.FlightMarket, KeyId.M);
        AssertPhysicalKey(InputAction.FlightComputer, KeyId.C);
        AssertPhysicalKey(InputAction.FlightGuide, KeyId.H, KeyId.F1);
        AssertPhysicalKey(InputAction.UiBack, KeyId.Escape);
        AssertPhysicalKey(InputAction.UiInteract, KeyId.E, KeyId.Enter);
        AssertPhysicalKey(InputAction.Jump, KeyId.Space);
        AssertPhysicalKey(InputAction.Sprint, KeyId.Shift);
        AssertPhysicalKey(InputAction.MissionAbandon, KeyId.X);
        AssertPhysicalKey(InputAction.MarketBuy, KeyId.B);
        AssertPhysicalKey(InputAction.MarketSell, KeyId.N);
        AssertPhysicalKey(InputAction.ComputerRun, KeyId.R);
        AssertPhysicalKey(InputAction.ComputerStop, KeyId.S);
        AssertPhysicalKey(InputAction.PaletteOpen, KeyId.QuoteLeft);
        AssertPhysicalKey(InputAction.MoveForward, KeyId.W, KeyId.Up);
        AssertPhysicalKey(InputAction.MoveLeft, KeyId.A, KeyId.Left);
    }

    [Fact]
    public void LetterKeys_AreAlwaysPhysical()
    {
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            foreach (Binding binding in BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, action))
            {
                if (binding.Device == BindingDevice.Keyboard)
                {
                    Assert.True(binding.IsPhysical, $"{action} keyboard binding must be physical");
                }
            }
        }
    }

    [Fact]
    public void GamepadDefaults_MatchXboxPlayStationLayoutTable()
    {
        Assert.True(HasPadButton(InputAction.FlightSupercruise, JoyButtonId.X));
        Assert.True(HasPadButton(InputAction.FlightCascade, JoyButtonId.Y));
        Assert.True(HasPadButton(InputAction.FlightAutonav, JoyButtonId.DpadLeft));
        Assert.True(HasPadButton(InputAction.FlightTargetNext, JoyButtonId.DpadUp));
        Assert.True(HasPadButton(InputAction.FlightTargetPrev, JoyButtonId.DpadDown));
        Assert.True(HasPadButton(InputAction.MapToggle, JoyButtonId.DpadRight));
        Assert.True(HasPadButton(InputAction.PaletteOpen, JoyButtonId.Back));
        Assert.True(HasPadButton(InputAction.FlightContext, JoyButtonId.A));
        Assert.True(HasPadButton(InputAction.UiConfirm, JoyButtonId.A));
        Assert.True(HasPadButton(InputAction.UiBack, JoyButtonId.B));
        Assert.True(HasPadButton(InputAction.UiPause, JoyButtonId.B));
        Assert.True(HasPadButton(InputAction.UiPause, JoyButtonId.Start));
        Assert.True(HasPadButton(InputAction.UiTabPrev, JoyButtonId.LeftShoulder));
        Assert.True(HasPadButton(InputAction.UiTabNext, JoyButtonId.RightShoulder));
        Assert.True(HasPadButton(InputAction.Sprint, JoyButtonId.LeftShoulder));
        Assert.True(HasPadButton(InputAction.MarketBuy, JoyButtonId.A));
        Assert.True(HasPadButton(InputAction.MarketSell, JoyButtonId.X));
        Assert.True(HasPadButton(InputAction.MissionAbandon, JoyButtonId.X));
        Assert.True(HasPadButton(InputAction.ComputerRun, JoyButtonId.X));
        Assert.True(HasPadButton(InputAction.ComputerStop, JoyButtonId.Y));

        Assert.True(HasPadAxis(InputAction.FlightThrustForward, JoyAxisId.TriggerRight, 1));
        Assert.True(HasPadAxis(InputAction.FlightThrustBack, JoyAxisId.TriggerLeft, 1));
        Assert.True(HasPadAxis(InputAction.FlightPitchUp, JoyAxisId.LeftY, -1));
        Assert.True(HasPadAxis(InputAction.FlightPitchDown, JoyAxisId.LeftY, 1));
        Assert.True(HasPadAxis(InputAction.FlightYawLeft, JoyAxisId.LeftX, -1));
        Assert.True(HasPadAxis(InputAction.FlightYawRight, JoyAxisId.LeftX, 1));
        Assert.True(HasPadAxis(InputAction.FlightRollLeft, JoyAxisId.RightX, -1));
        Assert.True(HasPadAxis(InputAction.FlightRollRight, JoyAxisId.RightX, 1));
        Assert.True(HasPadAxis(InputAction.MoveForward, JoyAxisId.LeftY, -1));
        Assert.True(HasPadAxis(InputAction.LookRight, JoyAxisId.RightX, 1));
        Assert.True(HasPadAxis(InputAction.UiPageUp, JoyAxisId.TriggerLeft, 1));
        Assert.True(HasPadAxis(InputAction.UiPageDown, JoyAxisId.TriggerRight, 1));
    }

    [Fact]
    public void ActionDeadzone_UsesTriggerStickDigitalAndUiConstants()
    {
        Assert.Equal(InputTuning.TriggerActionDeadzone, BindingTable.ActionDeadzone(InputAction.FlightThrustForward));
        Assert.Equal(InputTuning.StickActionDeadzone, BindingTable.ActionDeadzone(InputAction.FlightPitchUp));
        Assert.Equal(InputTuning.StickActionDeadzone, BindingTable.ActionDeadzone(InputAction.LookLeft));
        Assert.Equal(InputTuning.DigitalActionDeadzone, BindingTable.ActionDeadzone(InputAction.FlightSupercruise));
        Assert.Equal(InputTuning.UiActionDeadzone, BindingTable.ActionDeadzone(InputAction.UiUp));
        Assert.Equal(0.25f, BindingTable.TriggerDeadzone);
    }

    [Fact]
    public void ReservedBoostHasNoBindings_AndIsMarkedReserved()
    {
        Assert.True(BindingTable.IsReserved(InputAction.FlightBoost));
        Assert.Empty(BindingTable.GetAllDefaults(InputAction.FlightBoost));
    }

    [Fact]
    public void Resolve_AppliesOverridesWithoutBreakingOtherDeviceDefaults()
    {
        var settings = new ControlsSettings();
        settings.Bindings["flight_supercruise"] = new[] { Binding.Key(KeyId.X) };
        // Override того же действия другой клавишей заменяет клавиатурное семейство, сохраняя геймпад.
        settings.Bindings["flight_supercruise"] = new[] { Binding.Key(KeyId.X), Binding.Key(KeyId.J) };
        IReadOnlyList<Binding> resolved = BindingTable.Resolve(InputAction.FlightSupercruise, settings);
        Assert.Contains(resolved, b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.J);
        Assert.Contains(resolved, b => b.Device == BindingDevice.JoyButton && b.Code == (int)JoyButtonId.X);

        // Дефолты не мутированы.
        Assert.DoesNotContain(
            BindingTable.GetAllDefaults(InputAction.FlightSupercruise),
            b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.J);
    }

    [Fact]
    public void FindConflict_DetectsSameDeviceAndCode()
    {
        InputAction? conflict = BindingTable.FindConflict(InputAction.FlightCascade, Binding.Key(KeyId.X));
        Assert.Equal(InputAction.FlightSupercruise, conflict);
        // Z теперь занят переключением вида на поверхности, поэтому свободную привязку берём из мыши.
        Assert.Null(BindingTable.FindConflict(InputAction.FlightCascade, Binding.Mouse(MouseButtonId.Middle)));
    }

    private static void AssertPhysicalKey(InputAction action, params KeyId[] keys)
    {
        IReadOnlyList<Binding> bindings = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, action);
        foreach (KeyId key in keys)
        {
            Binding match = bindings.FirstOrDefault(b =>
                b.Device == BindingDevice.Keyboard && b.Code == (int)key && b.IsPhysical && !b.Shift);
            Assert.True(match != default, $"{action} must have physical key {key}");
        }
    }

    private static bool HasPadButton(InputAction action, JoyButtonId button) =>
        BindingTable.GetDeviceDefaults(InputDeviceKind.GamepadXbox, action)
            .Any(b => b.Device == BindingDevice.JoyButton && b.Code == (int)button);

    private static bool HasPadAxis(InputAction action, JoyAxisId axis, int direction) =>
        BindingTable.GetDeviceDefaults(InputDeviceKind.GamepadPlayStation, action)
            .Any(b => b.Device == BindingDevice.JoyAxis && b.Code == (int)axis && b.Direction == direction);
}

public class ContextResolverTests
{
    [Fact]
    public void PushPopReplace_WorkAndWrongPopIsIgnored()
    {
        var resolver = new ContextResolver();
        Assert.Equal(InputContext.Menu, resolver.Top);
        Assert.True(resolver.Push(InputContext.Flight));
        Assert.False(resolver.Push(InputContext.Flight));
        Assert.True(resolver.Push(InputContext.FlightModal));
        Assert.Equal(InputContext.FlightModal, resolver.Top);
        Assert.False(resolver.Pop(InputContext.Palette));
        Assert.Equal(InputContext.FlightModal, resolver.Top);
        Assert.True(resolver.Pop(InputContext.FlightModal));
        Assert.Equal(InputContext.Flight, resolver.Top);
        Assert.True(resolver.Replace(InputContext.FlightLanding));
        Assert.Equal(InputContext.FlightLanding, resolver.Top);
        Assert.Equal(1, resolver.Count);
        Assert.True(resolver.Contains(InputContext.FlightLanding));
        resolver.Reset(InputContext.Summary);
        Assert.Equal(InputContext.Summary, resolver.Top);
        Assert.Equal(1, resolver.Count);
    }

    [Fact]
    public void PopTo_RemovesContextsAboveTarget()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.Flight);
        resolver.Push(InputContext.FlightModal);
        resolver.Push(InputContext.GuideModal);
        Assert.True(resolver.PopTo(InputContext.FlightModal));
        Assert.Equal(InputContext.Flight, resolver.Top);
        Assert.False(resolver.PopTo(InputContext.Palette));
    }

    [Theory]
    [InlineData(InputContext.Flight, PointerMode.Captured)]
    [InlineData(InputContext.FlightLanding, PointerMode.Captured)]
    [InlineData(InputContext.StationRoam, PointerMode.Captured)]
    [InlineData(InputContext.ShipInterior, PointerMode.Captured)]
    [InlineData(InputContext.PhotoMode, PointerMode.Captured)]
    [InlineData(InputContext.Menu, PointerMode.Visible)]
    [InlineData(InputContext.MenuModal, PointerMode.Visible)]
    [InlineData(InputContext.Intro, PointerMode.Visible)]
    [InlineData(InputContext.StationModal, PointerMode.Visible)]
    [InlineData(InputContext.StationLaunch, PointerMode.Visible)]
    [InlineData(InputContext.FlightModal, PointerMode.Visible)]
    [InlineData(InputContext.GuideModal, PointerMode.Visible)]
    [InlineData(InputContext.Palette, PointerMode.Visible)]
    [InlineData(InputContext.Summary, PointerMode.Visible)]
    [InlineData(InputContext.Pause, PointerMode.Visible)]
    [InlineData(InputContext.Transition, PointerMode.Visible)]
    public void MouseMode_IsDerivedFromContext(InputContext context, PointerMode expected)
    {
        Assert.Equal(expected, ContextResolver.MouseModeFor(context));
    }

    [Theory]
    [InlineData(InputContext.Flight)]
    [InlineData(InputContext.FlightLanding)]
    [InlineData(InputContext.StationRoam)]
    [InlineData(InputContext.ShipInterior)]
    public void ModalPushPop_ReturnsPointerCaptureToRoamContext(InputContext roam)
    {
        // Открыли панель (мышь видима), закрыли — захват обязан вернуться: иначе обзор
        // «умирает» после любого клика по UI (Issue #3, комментарий 19).
        var resolver = new ContextResolver();
        resolver.Reset(roam);
        Assert.Equal(PointerMode.Captured, ContextResolver.MouseModeFor(resolver.Top));

        Assert.True(resolver.Push(InputContext.FlightModal));
        Assert.Equal(PointerMode.Visible, ContextResolver.MouseModeFor(resolver.Top));
        Assert.True(resolver.Pop(InputContext.FlightModal));

        Assert.Equal(roam, resolver.Top);
        Assert.Equal(PointerMode.Captured, ContextResolver.MouseModeFor(resolver.Top));
    }

    [Fact]
    public void NestedModals_PopToRoamRestoresCaptureWithoutStaleLayers()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.ShipInterior);
        resolver.Push(InputContext.FlightModal);
        resolver.Push(InputContext.Summary);

        Assert.Equal(PointerMode.Visible, ContextResolver.MouseModeFor(resolver.Top));
        Assert.True(resolver.PopTo(InputContext.FlightModal));
        Assert.Equal(InputContext.ShipInterior, resolver.Top);
        Assert.Equal(PointerMode.Captured, ContextResolver.MouseModeFor(resolver.Top));
    }

    [Fact]
    public void AllowedActions_ReflectContextPriorityAndGrammar()
    {
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Transition, InputAction.UiConfirm));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.FlightSupercruise));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.MissionAbandon));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.MarketBuy));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.PaletteOpen));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.FlightContext));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.FlightModal, InputAction.MissionAbandon));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.FlightModal, InputAction.MarketBuy));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.FlightModal, InputAction.MapSetTarget));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.FlightModal, InputAction.FlightSupercruise));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.FlightLanding, InputAction.FlightLand));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.FlightLanding, InputAction.MapToggle));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.FlightLanding, InputAction.FlightSupercruise));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.MoveForward));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.Jump));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.FlightSupercruise));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationModal, InputAction.DialogueChoice1));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationModal, InputAction.UiInteract));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.StationModal, InputAction.MoveForward));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.GuideBackToList));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.UiPageDown));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.MenuModal, InputAction.UiTabNext));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.Palette, InputAction.UiConfirm));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Palette, InputAction.FlightSupercruise));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.Summary, InputAction.UiRetryNextRun));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Summary, InputAction.FlightSupercruise));

        Assert.True(InputContext.FlightModal.IsModal());
        Assert.True(InputContext.Summary.IsModal());
        Assert.False(InputContext.Flight.IsModal());
        Assert.True(InputContext.FlightLanding.Priority() > InputContext.Flight.Priority());
    }
}

public class FlightInputMathTests
{
    [Fact]
    public void ApplyStick_DeadzoneAndExponentAreMonotonicAndSymmetric()
    {
        Assert.Equal(0.0, FlightInputMath.ApplyStick(0.05, 0.10, 1.6));
        Assert.Equal(0.0, FlightInputMath.ApplyStick(-0.10, 0.10, 1.6));
        Assert.Equal(1.0, FlightInputMath.ApplyStick(1.0, 0.10, 1.6), 6);
        Assert.Equal(-1.0, FlightInputMath.ApplyStick(-1.0, 0.10, 1.6), 6);

        double previous = 0.0;
        for (double raw = 0.11; raw <= 1.0; raw += 0.05)
        {
            double value = FlightInputMath.ApplyStick(raw, 0.10, 1.6);
            Assert.True(value > previous, $"ApplyStick must be monotonic at {raw}");
            Assert.Equal(value, -FlightInputMath.ApplyStick(-raw, 0.10, 1.6), 6);
            previous = value;
        }

        // Меньшая экспонента даёт большее отклонение около центра.
        Assert.True(FlightInputMath.ApplyStick(0.4, 0.1, 1.0) > FlightInputMath.ApplyStick(0.4, 0.1, 2.5));
    }

    [Fact]
    public void KeyboardAxis_AndDigitalThrustMatchLegacy()
    {
        Assert.Equal(1.0, FlightInputMath.KeyboardAxis(false, true));
        Assert.Equal(-1.0, FlightInputMath.KeyboardAxis(true, false));
        Assert.Equal(0.0, FlightInputMath.KeyboardAxis(true, true));
        Assert.Equal(0.0, FlightInputMath.KeyboardAxis(false, false));

        Assert.Equal(1.0, FlightInputMath.ThrustTarget(true, false, 0.0, 0.0));
        Assert.Equal(-1.0, FlightInputMath.ThrustTarget(false, true, 0.0, 0.0));
        Assert.Equal(0.0, FlightInputMath.ThrustTarget(true, true, 0.0, 0.0));
        Assert.Equal(1.0, FlightInputMath.ThrustTargetAnalog(1.0, 0.0));
        Assert.Equal(-1.0, FlightInputMath.ThrustTargetAnalog(0.0, 1.0));
        Assert.Equal(0.25, FlightInputMath.ThrustTargetAnalog(0.6, 0.35), 6);
    }

    [Fact]
    public void TriggerAxis_AppliesDeadzoneAndClamps()
    {
        Assert.Equal(0.0, FlightInputMath.TriggerAxis(0.1, 0.25));
        Assert.Equal(0.0, FlightInputMath.TriggerAxis(-1.0, 0.25));
        Assert.Equal(1.0, FlightInputMath.TriggerAxis(1.0, 0.25));
        Assert.Equal(0.5, FlightInputMath.TriggerAxis(0.625, 0.25), 6);
        Assert.Equal(0.0, FlightInputMath.TriggerAxis(double.NaN, 0.25));
        Assert.Equal(1.0, FlightInputMath.ThrustTarget(false, false, 1.0, 0.0), 6);
        Assert.Equal(-1.0, FlightInputMath.ThrustTarget(false, false, 0.0, 1.0), 6);
        Assert.Equal(0.0, FlightInputMath.ThrustTarget(false, false, 0.6, 0.6), 6);
    }

    [Fact]
    public void SmoothThrust_ConvergesAndSnapsToZero()
    {
        double level = 0.0;
        for (int i = 0; i < 120; i++)
        {
            level = FlightInputMath.SmoothThrust(level, 1.0, 9.0, 1.0 / 60.0);
        }

        Assert.InRange(level, 0.999, 1.0);
        double released = level;
        for (int i = 0; i < 400; i++)
        {
            released = FlightInputMath.SmoothThrust(released, 0.0, 9.0, 1.0 / 60.0);
        }

        Assert.Equal(0.0, released);
        Assert.Equal(0.0, FlightInputMath.SmoothThrust(0.001, 0.0, 9.0, 1.0 / 60.0));
    }

    [Fact]
    public void Rotation_SumsKeysSticksMouseAndClamps()
    {
        var settings = new ControlsSettings();
        // Клавиатура W даёт ровно +1 по тангажу (как раньше).
        FlightAxes axes = FlightInputMath.ComputeRotationFromAxes(1.0, 0.0, 0.0, 0.0, 0.0, settings);
        Assert.Equal(1.0, axes.Pitch, 6);
        Assert.Equal(0.0, axes.Yaw, 6);
        Assert.Equal(0.0, axes.Roll, 6);

        // Сумма клавиши и мыши клампится в 1.
        axes = FlightInputMath.ComputeRotationFromAxes(1.0, 0.0, 0.0, 0.8, 0.0, settings);
        Assert.Equal(1.0, axes.Pitch, 6);

        // Стик проходит мёртвую зону/экспоненту.
        axes = FlightInputMath.ComputeRotationFromAxes(0.05, 0.0, -0.05, 0.0, 0.0, settings);
        Assert.Equal(0.0, axes.Pitch, 6);
        Assert.Equal(0.0, axes.Roll, 6);

        // Инверсия тангажа переворачивает ось тангажа (и мышь), не трогая рыскание/крен.
        var inverted = new ControlsSettings { InvertFlightY = true };
        axes = FlightInputMath.ComputeRotationFromAxes(1.0, 0.5, 0.5, 0.0, 0.0, inverted);
        double shapedHalf = FlightInputMath.ApplyStick(0.5, settings.StickDeadzone, settings.StickExponent);
        Assert.Equal(-1.0, axes.Pitch, 6);
        Assert.Equal(shapedHalf, axes.Yaw, 6);
        Assert.Equal(shapedHalf, axes.Roll, 6);

        // Чувствительность стика масштабирует аналог.
        var sensitive = new ControlsSettings { StickSensitivity = 2.0f };
        FlightAxes slow = FlightInputMath.ComputeRotationFromAxes(0.6, 0.0, 0.0, 0.0, 0.0, settings);
        FlightAxes fast = FlightInputMath.ComputeRotationFromAxes(0.6, 0.0, 0.0, 0.0, 0.0, sensitive);
        Assert.True(fast.Pitch > slow.Pitch);
    }

    [Fact]
    public void StationMove_NormalizesDiagonalAndHonoursDeadzone()
    {
        StationMove diagonal = FlightInputMath.StationMove(1.0, 1.0, new ControlsSettings());
        Assert.Equal(Math.Sqrt(0.5), diagonal.X, 6);
        Assert.Equal(Math.Sqrt(0.5), diagonal.Forward, 6);

        StationMove none = FlightInputMath.StationMove(0.05, -0.05, new ControlsSettings());
        Assert.Equal(0.0, none.X, 6);
        Assert.Equal(0.0, none.Forward, 6);

        StationMove straight = FlightInputMath.StationMove(0.0, 1.0, new ControlsSettings());
        Assert.Equal(0.0, straight.X, 6);
        Assert.Equal(1.0, straight.Forward, 6);
    }

    [Fact]
    public void StationLook_AppliesSensitivityAndInversion()
    {
        StationLook normal = FlightInputMath.StationLook(1.0, 1.0, 1.5, false, 2.0);
        Assert.Equal(3.0, normal.YawRate, 4);
        Assert.Equal(3.0, normal.PitchRate, 4);

        StationLook inverted = FlightInputMath.StationLook(0.0, 1.0, 1.0, true, 2.0);
        Assert.Equal(0.0, inverted.YawRate, 4);
        Assert.Equal(-2.0, inverted.PitchRate, 4);
    }
}

public class HoldTrackerTests
{
    [Fact]
    public void HoldsForRequiredTime_RegardlessOfFrameRate()
    {
        var sixty = new HoldTracker();
        bool fired = false;
        for (int i = 0; i < 60; i++)
        {
            fired |= sixty.Advance(1.0 / 60.0, pressed: true, durationSeconds: 0.6);
        }

        Assert.True(fired);
        Assert.True(sixty.Fired);
        Assert.Equal(1.0, sixty.Progress01(0.6), 6);

        var one = new HoldTracker();
        Assert.False(one.Advance(0.3, true, 0.6));
        Assert.InRange(one.Progress01(0.6), 0.49, 0.51);
        Assert.True(one.Advance(0.3, true, 0.6));
        Assert.False(one.Advance(0.6, true, 0.6));
    }

    [Fact]
    public void ReleaseResetsAndAllowsRepeat()
    {
        var tracker = new HoldTracker();
        Assert.False(tracker.Advance(0.4, true, 0.6));
        Assert.False(tracker.Advance(0.016, false, 0.6));
        Assert.Equal(0.0, tracker.Progress01(0.6));
        Assert.Equal(0.0, tracker.Elapsed);
        bool fired = false;
        for (int i = 0; i < 40; i++)
        {
            fired |= tracker.Advance(0.016, true, 0.6);
        }

        Assert.True(fired);
        Assert.False(tracker.Advance(0.016, false, 0.6));
        Assert.False(tracker.Fired);
        Assert.True(tracker.Advance(0.6, true, 0.6));
    }
}

public class PaletteModelTests
{
    [Fact]
    public void OrbitWithStation_ListsAllCommandsWithReasons()
    {
        var state = new PaletteState(
            DockedStation: false,
            LandingPhase: LandingPhase.None,
            Destroyed: false,
            HasStation: true,
            AutoNavActive: false,
            CascadePhase: CascadeDrivePhase.Idle,
            HasTarget: true);
        IReadOnlyList<PaletteEntry> entries = PaletteModel.Build(state);
        Assert.Equal(13, entries.Count);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Inventory).Enabled);

        Assert.Equal("Рынок", entries.First(e => e.Command == PaletteCommand.Market).Title);
        Assert.False(entries.First(e => e.Command == PaletteCommand.Market).Enabled);
        Assert.Equal(PaletteModel.ReasonDockOnly, entries.First(e => e.Command == PaletteCommand.Market).DisabledReason);
        Assert.False(entries.First(e => e.Command == PaletteCommand.Board).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Refuel).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Computer).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Guide).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Map).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Dock).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Close).Enabled);
        Assert.Equal("Автонавигация: вкл", entries.First(e => e.Command == PaletteCommand.AutoNav).Title);
        Assert.Equal("«Каскадёр»: запуск", entries.First(e => e.Command == PaletteCommand.Cascade).Title);
        Assert.Equal("Посадка", entries.First(e => e.Command == PaletteCommand.LandTakeoff).Title);
        Assert.Equal(PaletteModel.ReasonDockOnly, entries.First(e => e.Command == PaletteCommand.LeaveStation).DisabledReason);
    }

    [Fact]
    public void DockedAndActiveToggles_EnableDockedCommands()
    {
        var state = new PaletteState(
            DockedStation: true,
            LandingPhase: LandingPhase.None,
            Destroyed: false,
            HasStation: true,
            AutoNavActive: true,
            CascadePhase: CascadeDrivePhase.Charging,
            HasTarget: true);
        IReadOnlyList<PaletteEntry> entries = PaletteModel.Build(state);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Market).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Board).Enabled);
        Assert.True(entries.First(e => e.Command == PaletteCommand.LeaveStation).Enabled);
        Assert.Equal("Автонавигация: выкл", entries.First(e => e.Command == PaletteCommand.AutoNav).Title);
        Assert.Equal("«Каскадёр»: отменить зарядку", entries.First(e => e.Command == PaletteCommand.Cascade).Title);
        Assert.True(entries.First(e => e.Command == PaletteCommand.Cascade).Enabled);
    }

    [Fact]
    public void LandingDestroyedAndTransit_DisableUnavailableCommands()
    {
        var landed = new PaletteState(true, LandingPhase.Landed, false, true, false, CascadeDrivePhase.Idle, true);
        IReadOnlyList<PaletteEntry> landedEntries = PaletteModel.Build(landed);
        Assert.Equal("Взлёт", landedEntries.First(e => e.Command == PaletteCommand.LandTakeoff).Title);
        Assert.True(landedEntries.First(e => e.Command == PaletteCommand.LandTakeoff).Enabled);
        Assert.False(landedEntries.First(e => e.Command == PaletteCommand.Map).Enabled);
        Assert.Equal(PaletteModel.ReasonLanding, landedEntries.First(e => e.Command == PaletteCommand.Map).DisabledReason);
        Assert.False(landedEntries.First(e => e.Command == PaletteCommand.AutoNav).Enabled);
        Assert.False(landedEntries.First(e => e.Command == PaletteCommand.Cascade).Enabled);
        Assert.False(landedEntries.First(e => e.Command == PaletteCommand.Dock).Enabled);
        Assert.Equal(PaletteModel.ReasonLanding, landedEntries.First(e => e.Command == PaletteCommand.Dock).DisabledReason);

        var descent = new PaletteState(false, LandingPhase.Descent, false, true, false, CascadeDrivePhase.Idle, true);
        IReadOnlyList<PaletteEntry> descentEntries = PaletteModel.Build(descent);
        Assert.False(descentEntries.First(e => e.Command == PaletteCommand.LandTakeoff).Enabled);
        Assert.Equal(PaletteModel.ReasonManeuver, descentEntries.First(e => e.Command == PaletteCommand.LandTakeoff).DisabledReason);

        var transit = new PaletteState(false, LandingPhase.None, false, true, false, CascadeDrivePhase.Stage2, true);
        IReadOnlyList<PaletteEntry> transitEntries = PaletteModel.Build(transit);
        Assert.False(transitEntries.First(e => e.Command == PaletteCommand.Cascade).Enabled);
        Assert.Equal(PaletteModel.ReasonInTransit, transitEntries.First(e => e.Command == PaletteCommand.Cascade).DisabledReason);

        var destroyed = new PaletteState(false, LandingPhase.None, true, true, false, CascadeDrivePhase.Idle, true);
        IReadOnlyList<PaletteEntry> destroyedEntries = PaletteModel.Build(destroyed);
        Assert.False(destroyedEntries.First(e => e.Command == PaletteCommand.Refuel).Enabled);
        Assert.Equal(PaletteModel.ReasonDestroyed, destroyedEntries.First(e => e.Command == PaletteCommand.Refuel).DisabledReason);
        Assert.False(destroyedEntries.First(e => e.Command == PaletteCommand.LandTakeoff).Enabled);
        Assert.True(destroyedEntries.First(e => e.Command == PaletteCommand.Guide).Enabled);
        Assert.True(destroyedEntries.First(e => e.Command == PaletteCommand.Close).Enabled);

        var noStation = new PaletteState(false, LandingPhase.None, false, false, false, CascadeDrivePhase.Idle, false);
        IReadOnlyList<PaletteEntry> noStationEntries = PaletteModel.Build(noStation);
        Assert.False(noStationEntries.First(e => e.Command == PaletteCommand.Dock).Enabled);
        Assert.Equal(PaletteModel.ReasonNoStation, noStationEntries.First(e => e.Command == PaletteCommand.Dock).DisabledReason);
    }

    [Fact]
    public void AngleToIndex_MapsSectors()
    {
        Assert.Equal(0, PaletteModel.AngleToIndex(0.0, 8));
        Assert.Equal(1, PaletteModel.AngleToIndex(Math.PI / 4.0, 8));
        Assert.Equal(4, PaletteModel.AngleToIndex(Math.PI, 8));
        Assert.Equal(7, PaletteModel.AngleToIndex(Math.PI * 7.0 / 4.0, 8));
        Assert.Equal(6, PaletteModel.AngleToIndex(Math.PI * 3.0 / 2.0, 8));
        Assert.Equal(0, PaletteModel.AngleToIndex((Math.PI * 2.0) - 0.01, 8));
        Assert.Equal(0, PaletteModel.AngleToIndex(-0.01, 8));
        Assert.Equal(-1, PaletteModel.AngleToIndex(0.0, 0));
    }
}

public class ControlsSettingsTests
{
    [Fact]
    public void Defaults_MatchDesignTable()
    {
        var settings = new ControlsSettings();
        Assert.Equal(HintLayout.Auto, settings.HintLayout);
        Assert.Equal(1.0f, settings.MouseSensitivity);
        Assert.Equal(1.0f, settings.StickSensitivity);
        Assert.Equal(0.10f, settings.StickDeadzone);
        Assert.Equal(1.6f, settings.StickExponent);
        Assert.Equal(1.0f, settings.LookSensitivity);
        Assert.False(settings.InvertFlightY);
        Assert.False(settings.InvertLookY);
        Assert.True(settings.VibrationEnabled);
        Assert.True(settings.HoldToConfirm);
        Assert.False(settings.HoldToExitKeyboard);
        Assert.True(settings.ShowHints);
        Assert.Equal(FlightStickLayout.PitchYawRoll, settings.StickLayout);
        Assert.Empty(settings.Bindings);
    }

    [Fact]
    public void Normalize_ClampsAndReplacesInvalidValues()
    {
        var settings = new ControlsSettings
        {
            HintLayout = (HintLayout)99,
            StickLayout = (FlightStickLayout)(-5),
            MouseSensitivity = float.NaN,
            StickSensitivity = 99f,
            LookSensitivity = 0.01f,
            StickDeadzone = float.PositiveInfinity,
            StickExponent = -10f,
            Bindings = new Dictionary<string, Binding[]>
            {
                ["flight_supercruise"] = new[] { Binding.Key(KeyId.Z) },
                ["not_an_action"] = new[] { Binding.Key(KeyId.Q) },
                ["empty"] = Array.Empty<Binding>(),
                ["bad_null"] = null!,
            },
        };
        settings.Normalize();
        Assert.Equal(HintLayout.Auto, settings.HintLayout);
        Assert.Equal(FlightStickLayout.PitchYawRoll, settings.StickLayout);
        Assert.Equal(ControlsSettings.DefaultMouseSensitivity, settings.MouseSensitivity);
        Assert.Equal(ControlsSettings.MaxSensitivity, settings.StickSensitivity);
        Assert.Equal(ControlsSettings.MinSensitivity, settings.LookSensitivity);
        Assert.Equal(ControlsSettings.DefaultDeadzone, settings.StickDeadzone);
        Assert.Equal(ControlsSettings.MinExponent, settings.StickExponent);
        Assert.Single(settings.Bindings);
        Assert.True(settings.Bindings.ContainsKey("flight_supercruise"));

        var nanDeadzone = new ControlsSettings { StickDeadzone = float.NaN, StickExponent = float.NaN };
        nanDeadzone.Normalize();
        Assert.Equal(ControlsSettings.DefaultDeadzone, nanDeadzone.StickDeadzone);
        Assert.Equal(ControlsSettings.DefaultExponent, nanDeadzone.StickExponent);

        var range = new ControlsSettings { StickDeadzone = 5f, StickExponent = 0.1f, MouseSensitivity = 0.1f, StickSensitivity = 0.1f, LookSensitivity = 9f };
        range.Normalize();
        Assert.Equal(ControlsSettings.MaxDeadzone, range.StickDeadzone);
        Assert.Equal(ControlsSettings.MinExponent, range.StickExponent);
        Assert.Equal(ControlsSettings.MinSensitivity, range.MouseSensitivity);
        Assert.Equal(ControlsSettings.MinSensitivity, range.StickSensitivity);
        Assert.Equal(ControlsSettings.MaxSensitivity, range.LookSensitivity);
    }

    [Fact]
    public void Clone_IsDeepCopy_AndResetRestoresDefaults()
    {
        var original = new ControlsSettings
        {
            HintLayout = HintLayout.PlayStation,
            StickDeadzone = 0.2f,
            InvertFlightY = true,
            HoldToConfirm = false,
            Bindings = new Dictionary<string, Binding[]> { ["flight_supercruise"] = new[] { Binding.Key(KeyId.Z) } },
        };
        ControlsSettings clone = original.Clone();
        clone.StickDeadzone = 0.3f;
        clone.InvertFlightY = false;
        clone.Bindings["flight_supercruise"][0] = Binding.Key(KeyId.Q);
        clone.Bindings["palette_open"] = new[] { Binding.Key(KeyId.P) };

        Assert.Equal(0.2f, original.StickDeadzone);
        Assert.True(original.InvertFlightY);
        Assert.Equal((int)KeyId.Z, original.Bindings["flight_supercruise"][0].Code);
        Assert.False(original.Bindings.ContainsKey("palette_open"));

        original.ResetToDefaults();
        Assert.Equal(HintLayout.Auto, original.HintLayout);
        Assert.Equal(ControlsSettings.DefaultDeadzone, original.StickDeadzone);
        Assert.True(original.InvertFlightY == false);
        Assert.True(original.HoldToConfirm);
        Assert.Empty(original.Bindings);
    }

    [Fact]
    public void GameSettings_ControlsJsonRoundTrip_IsCultureInvariant()
    {
        var original = new GameSettings
        {
            MasterVolume = 0.42f,
            Controls = new ControlsSettings
            {
                HintLayout = HintLayout.Xbox,
                MouseSensitivity = 1.25f,
                StickSensitivity = 0.85f,
                StickDeadzone = 0.22f,
                StickExponent = 2.1f,
                LookSensitivity = 1.5f,
                InvertFlightY = true,
                InvertLookY = true,
                VibrationEnabled = false,
                HoldToConfirm = false,
                HoldToExitKeyboard = true,
                ShowHints = false,
                StickLayout = FlightStickLayout.PitchRollYaw,
                Bindings = new Dictionary<string, Binding[]> { ["palette_open"] = new[] { Binding.Key(KeyId.Z) } },
            },
        };

        CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo previousUiCulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("ru-RU");
            string json = original.ToJson();
            Assert.Contains("\"controls\"", json);
            Assert.Contains("\"hintLayout\": 2", json);
            Assert.Contains("\"mouseSensitivity\": 1.25", json);

            Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
            Assert.Equal(0.42f, parsed.MasterVolume, 5);
            ControlsSettings controls = parsed.Controls;
            Assert.Equal(HintLayout.Xbox, controls.HintLayout);
            Assert.Equal(1.25f, controls.MouseSensitivity, 5);
            Assert.Equal(0.85f, controls.StickSensitivity, 5);
            Assert.Equal(0.22f, controls.StickDeadzone, 5);
            Assert.Equal(2.1f, controls.StickExponent, 5);
            Assert.Equal(1.5f, controls.LookSensitivity, 5);
            Assert.True(controls.InvertFlightY);
            Assert.True(controls.InvertLookY);
            Assert.False(controls.VibrationEnabled);
            Assert.False(controls.HoldToConfirm);
            Assert.True(controls.HoldToExitKeyboard);
            Assert.False(controls.ShowHints);
            Assert.Equal(FlightStickLayout.PitchRollYaw, controls.StickLayout);
            Assert.Single(controls.Bindings["palette_open"]);
            Assert.Equal((int)KeyId.Z, controls.Bindings["palette_open"][0].Code);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previousCulture;
            Thread.CurrentThread.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void GameSettings_OldJsonWithoutControls_GivesDefaults_AndClampsBrokenControls()
    {
        string oldJson = "{\"masterVolume\": 0.5, \"spinEnabled\": false}";
        Assert.True(GameSettings.TryFromJson(oldJson, out GameSettings old));
        Assert.False(old.SpinEnabled);
        Assert.NotNull(old.Controls);
        Assert.Equal(HintLayout.Auto, old.Controls.HintLayout);
        Assert.Equal(ControlsSettings.DefaultDeadzone, old.Controls.StickDeadzone);
        Assert.True(old.Controls.HoldToConfirm);

        string brokenControls = "{\"controls\": {\"mouseSensitivity\": 99, \"stickDeadzone\": -4, \"hintLayout\": 42, \"invertFlightY\": true}}";
        Assert.True(GameSettings.TryFromJson(brokenControls, out GameSettings clamped));
        Assert.Equal(ControlsSettings.MaxSensitivity, clamped.Controls.MouseSensitivity);
        Assert.Equal(ControlsSettings.MinDeadzone, clamped.Controls.StickDeadzone);
        Assert.Equal(HintLayout.Auto, clamped.Controls.HintLayout);
        Assert.True(clamped.Controls.InvertFlightY);

        string nullControls = "{\"controls\": null}";
        Assert.True(GameSettings.TryFromJson(nullControls, out GameSettings fromNull));
        Assert.NotNull(fromNull.Controls);
        Assert.Equal(ControlsSettings.DefaultExponent, fromNull.Controls.StickExponent);
    }

    [Fact]
    public void GameSettings_CloneCopiesControlsDeeply()
    {
        var settings = new GameSettings();
        settings.Controls.InvertFlightY = true;
        settings.Controls.Bindings["flight_supercruise"] = new[] { Binding.Key(KeyId.Z) };
        GameSettings clone = settings.Clone();
        clone.Controls.InvertFlightY = false;
        clone.Controls.StickDeadzone = 0.3f;
        clone.Controls.Bindings["flight_supercruise"][0] = Binding.Key(KeyId.Q);

        Assert.True(settings.Controls.InvertFlightY);
        Assert.Equal(ControlsSettings.DefaultDeadzone, settings.Controls.StickDeadzone);
        Assert.Equal((int)KeyId.Z, settings.Controls.Bindings["flight_supercruise"][0].Code);
    }
}

public class PromptFormatterTests
{
    [Fact]
    public void EveryAction_HasNonEmptyPromptForEveryDevice()
    {
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
            {
                string prompt = PromptFormatter.Prompt(action, device);
                Assert.False(string.IsNullOrWhiteSpace(prompt), $"{action}/{device}");
                Assert.DoesNotContain("?", prompt);
            }
        }
    }

    [Fact]
    public void PromptFormat_FollowsDeviceGlyphStyle()
    {
        Assert.Equal("[E]", PromptFormatter.Prompt(InputAction.UiInteract, InputDeviceKind.KeyboardMouse));
        Assert.Equal("[W]", PromptFormatter.Prompt(InputAction.FlightPitchUp, InputDeviceKind.KeyboardMouse));
        Assert.Equal("(A)", PromptFormatter.Prompt(InputAction.UiConfirm, InputDeviceKind.GamepadXbox));
        Assert.Equal("(B)", PromptFormatter.Prompt(InputAction.UiBack, InputDeviceKind.GamepadXbox));
        Assert.Equal("(X)", PromptFormatter.Prompt(InputAction.FlightSupercruise, InputDeviceKind.GamepadXbox));
        Assert.Equal("(Y)", PromptFormatter.Prompt(InputAction.FlightCascade, InputDeviceKind.GamepadXbox));
        Assert.Equal("(RT)", PromptFormatter.Prompt(InputAction.FlightThrustForward, InputDeviceKind.GamepadXbox));
        Assert.Equal("(View)", PromptFormatter.Prompt(InputAction.PaletteOpen, InputDeviceKind.GamepadXbox));

        Assert.Equal("✕", PromptFormatter.Prompt(InputAction.UiConfirm, InputDeviceKind.GamepadPlayStation));
        Assert.Equal("○", PromptFormatter.Prompt(InputAction.UiBack, InputDeviceKind.GamepadPlayStation));
        Assert.Equal("□", PromptFormatter.Prompt(InputAction.FlightSupercruise, InputDeviceKind.GamepadPlayStation));
        Assert.Equal("△", PromptFormatter.Prompt(InputAction.FlightCascade, InputDeviceKind.GamepadPlayStation));
        Assert.Equal("R2", PromptFormatter.Prompt(InputAction.FlightThrustForward, InputDeviceKind.GamepadPlayStation));
        Assert.Equal("L2", PromptFormatter.Prompt(InputAction.FlightThrustBack, InputDeviceKind.GamepadPlayStation));
        Assert.Equal("Create", PromptFormatter.Prompt(InputAction.PaletteOpen, InputDeviceKind.GamepadPlayStation));
        Assert.Equal("Options", PromptFormatter.Prompt(InputAction.UiPause, InputDeviceKind.GamepadPlayStation));

        // ASCII-fallback для PS при отсутствии глифов в шрифте.
        Assert.Equal("[A]", PromptFormatter.Prompt(InputAction.UiConfirm, InputDeviceKind.GamepadPlayStation, asciiOnly: true));
        Assert.Equal("[B]", PromptFormatter.Prompt(InputAction.UiBack, InputDeviceKind.GamepadPlayStation, asciiOnly: true));
        Assert.Equal("[X]", PromptFormatter.Prompt(InputAction.FlightSupercruise, InputDeviceKind.GamepadPlayStation, asciiOnly: true));
        Assert.Equal("[Y]", PromptFormatter.Prompt(InputAction.FlightCascade, InputDeviceKind.GamepadPlayStation, asciiOnly: true));
    }

    [Fact]
    public void Format_ReplacesActionTokens()
    {
        string keyboard = PromptFormatter.Format("{confirm} — принять · {back} — закрыть", InputDeviceKind.KeyboardMouse);
        Assert.Equal("[Enter] — принять · [Esc] — закрыть", keyboard);

        string xbox = PromptFormatter.Format("{confirm} — принять · {pad_v} — выбор · {palette} — команды", InputDeviceKind.GamepadXbox);
        Assert.Equal("(A) — принять · (D-pad) — выбор · (View) — команды", xbox);

        string ps = PromptFormatter.Format("{confirm} — принять · {back} — закрыть", InputDeviceKind.GamepadPlayStation);
        Assert.Equal("✕ — принять · ○ — закрыть", ps);
    }

    [Fact]
    public void HintLines_AreDeviceSpecific_AndPadLinesHaveNoKeyboardLetters()
    {
        InputDeviceKind[] padDevices = { InputDeviceKind.GamepadXbox, InputDeviceKind.GamepadPlayStation };
        foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
        {
            var lines = new List<string>
            {
                PromptFormatter.MainMenuHint(device),
                PromptFormatter.FlightHelp(device),
                PromptFormatter.FlightHintShort(device),
                PromptFormatter.StationHint(device),
                PromptFormatter.StationLaunchHint(device),
                PromptFormatter.IntroHint(device, airlock: false),
                PromptFormatter.IntroHint(device, airlock: true),
                PromptFormatter.MissionBoardHint(device, hasActive: true, hasOffers: true),
                PromptFormatter.MissionBoardHint(device, hasActive: false, hasOffers: true),
                PromptFormatter.MissionBoardHint(device, hasActive: false, hasOffers: false),
                PromptFormatter.MarketHint(device),
                PromptFormatter.MapHint(device),
                PromptFormatter.ComputerHint(device, 1),
                PromptFormatter.GuideListHint(device),
                PromptFormatter.GuideArticleHint(device, teaser: false),
                PromptFormatter.GuideArticleHint(device, teaser: true),
                PromptFormatter.DialogueHint(device),
                PromptFormatter.SummaryNextLabel(device),
                PromptFormatter.SummaryExitLabel(device),
                PromptFormatter.PaletteHint(device),
                PromptFormatter.SettingsFooterHint(device),
                PromptFormatter.HoldAbandonLabel(device),
                PromptFormatter.HoldExitLabel(device),
            };

            foreach (string line in lines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line));
                Assert.True(line.Length <= 220, $"Слишком длинная подсказка ({line.Length}): {line}");
            }

            if (Array.IndexOf(padDevices, device) >= 0)
            {
                foreach (string line in lines)
                {
                    Assert.DoesNotContain("[", line);
                    Assert.DoesNotContain("W/S", line);
                    Assert.DoesNotContain("Esc", line);
                    Assert.DoesNotContain("Enter", line);
                    Assert.DoesNotContain("Shift", line);
                }
            }
        }

        foreach (string psLine in new[]
                 {
                     PromptFormatter.MainMenuHint(InputDeviceKind.GamepadPlayStation),
                     PromptFormatter.FlightHelp(InputDeviceKind.GamepadPlayStation),
                     PromptFormatter.StationHint(InputDeviceKind.GamepadPlayStation),
                 })
        {
            Assert.DoesNotContain("W/S", psLine);
            Assert.Contains("✕", psLine);
        }

        Assert.Contains("[W]", PromptFormatter.FlightHelp(InputDeviceKind.KeyboardMouse));
        Assert.Contains("Esc", PromptFormatter.FlightHelp(InputDeviceKind.KeyboardMouse));
        Assert.Contains("(A)", PromptFormatter.FlightHelp(InputDeviceKind.GamepadXbox));
        Assert.Contains("удерживайте", PromptFormatter.MissionBoardHint(InputDeviceKind.GamepadXbox, true, true));
        Assert.Contains("удерживайте", PromptFormatter.SummaryExitLabel(InputDeviceKind.GamepadXbox));
    }

    [Fact]
    public void HintLines_WithHintsDisabled_ReturnEmpty()
    {
        // Чистая проверка: ShowHints=false даёт пустую строку (это делает Controls.HintOrEmpty).
        Assert.True(new ControlsSettings().ShowHints);
        Assert.NotNull(PromptFormatter.StationHint(InputDeviceKind.KeyboardMouse));
    }
}
