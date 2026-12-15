using System.Linq;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Распределение органов управления в зависимости от режима запущенной сессии.</summary>
public sealed class FlightControlTests
{
    [Theory]
    [InlineData(InputAction.FlightPitchUp, InputAction.FlightLiftUp, KeyId.W, KeyId.Up)]
    [InlineData(InputAction.FlightPitchDown, InputAction.FlightLiftDown, KeyId.S, KeyId.Down)]
    [InlineData(InputAction.FlightRollLeft, InputAction.FlightStrafeLeft, KeyId.A, KeyId.Left)]
    [InlineData(InputAction.FlightRollRight, InputAction.FlightStrafeRight, KeyId.D, KeyId.Right)]
    public void ArrowsHaveOnlyOneRolePerProfile(InputAction rotation, InputAction thrust, KeyId key, KeyId arrow)
    {
        var settings = new ControlsSettings();
        var classic = BindingTable.Resolve(rotation, settings, FlightMode.EliteAligned);
        var frontier = BindingTable.Resolve(rotation, settings, FlightMode.Newtonian);
        Assert.Contains(Binding.Key(key), classic);
        Assert.Contains(Binding.Key(key), frontier);
        Assert.Contains(Binding.Key(arrow), classic);
        Assert.DoesNotContain(Binding.Key(arrow), frontier);
        Assert.Empty(BindingTable.Resolve(thrust, settings, FlightMode.EliteAligned));
        Assert.Contains(Binding.Key(arrow), BindingTable.Resolve(thrust, settings, FlightMode.Newtonian));
    }

    [Fact]
    public void RightStickTranslatesWithoutRoll_AndBumpersStillRoll()
    {
        var settings = new ControlsSettings();
        var roll = BindingTable.Resolve(InputAction.FlightRollRight, settings, FlightMode.Newtonian);
        Assert.Contains(Binding.Joy(JoyButtonId.RightShoulder), roll);
        Assert.DoesNotContain(roll, b => b.Device == BindingDevice.JoyAxis);
        Assert.Contains(Binding.Axis(JoyAxisId.RightX, 1, BindingTable.StickDeadzone),
            BindingTable.Resolve(InputAction.FlightStrafeRight, settings, FlightMode.Newtonian));
        Assert.Contains(Binding.Axis(JoyAxisId.RightY, -1, BindingTable.StickDeadzone),
            BindingTable.Resolve(InputAction.FlightLiftUp, settings, FlightMode.Newtonian));
    }

    [Fact]
    public void DigitalControlsIgnoreStickSensitivityAndInversion_SmallAnalogInputUsesOneDeadzone()
    {
        var settings = new ControlsSettings
        {
            StickDeadzone = 0.05f, StickExponent = 1f, StickSensitivity = 0.5f, InvertFlightY = true,
        };
        var axes = FlightInputMath.ComputeRotation(true, false, false, false, true, false,
            0.0, 0.1, 0.0, 0.0, 0.0, settings);
        Assert.Equal(1.0, axes.Pitch);
        Assert.Equal(-1.0, axes.Roll);
        Assert.Equal((0.1 - 0.05) / 0.95 * 0.5, axes.Yaw, 6);
    }

    [Fact]
    public void FrontierShowsManualControlsAndDisablesAssistedTravel()
    {
        var state = new PaletteState(false, LandingPhase.None, false, true, false,
            CascadeDrivePhase.Idle, true, FlightMode.Newtonian);
        var entries = PaletteModel.Build(state);
        foreach (var command in new[] { PaletteCommand.AutoNav, PaletteCommand.Cascade })
        {
            var entry = entries.Single(e => e.Command == command);
            Assert.False(entry.Enabled);
            Assert.Contains("ClassicElite", entry.DisabledReason);
        }

        Assert.True(entries.Single(e => e.Command == PaletteCommand.Dock).Enabled);
        foreach (var device in System.Enum.GetValues<InputDeviceKind>())
        {
            string text = PromptFormatter.FlightHelp(device, mode: FlightMode.Newtonian);
            Assert.DoesNotContain("Каскадёр", text);
            Assert.DoesNotContain("авто", text);
            Assert.DoesNotContain("{", text);
            Assert.Contains("смещение", text);
        }
    }
}
