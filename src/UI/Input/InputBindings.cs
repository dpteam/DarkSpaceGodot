using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Input;

/// <summary>
/// Мост между чистой <see cref="BindingTable"/> и Godot InputMap: регистрирует канонические
/// действия в рантайме (клавиши — только через PhysicalKeycode), досыпает физические клавиши
/// и геймпад во встроенные ui_* для Control-экранов и выставляет мёртвые зоны.
/// </summary>
public static class InputBindings
{
    // Пара дополнительных действий отделяет кнопки от аналогового ввода до применения кривой.
    // Основное действие остаётся общим для навигации по панелям.
    private static readonly Dictionary<InputAction, (StringName Buttons, StringName Stick)> FlightAxes = new();

    internal static (StringName Buttons, StringName Stick) AxisNames(InputAction action) => FlightAxes[action];

    private static readonly HashSet<string> PreserveBuiltIn = new(StringComparer.Ordinal)
    {
        "ui_up",
        "ui_down",
        "ui_left",
        "ui_right",
    };

    /// <summary>Регистрирует/перерегистрирует все действия по текущим настройкам управления.</summary>
    public static void RegisterAll(ControlsSettings settings, FlightMode mode = FlightMode.EliteAligned)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            string name = action.ToActionName();
            float deadzone = BindingTable.ActionDeadzone(action);
            if (!InputMap.HasAction(name))
            {
                InputMap.AddAction(name, deadzone);
            }
            else if (!PreserveBuiltIn.Contains(name))
            {
                InputMap.ActionEraseEvents(name);
            }

            bool splitAxis = BindingTable.IsFlightAxis(action);
            if (splitAxis)
            {
                if (!FlightAxes.TryGetValue(action, out var names))
                {
                    names = (name + "_buttons", name + "_stick");
                    FlightAxes.Add(action, names);
                    InputMap.AddAction(names.Buttons);
                    InputMap.AddAction(names.Stick, 0f);
                }
                else
                {
                    InputMap.ActionEraseEvents(names.Buttons);
                    InputMap.ActionEraseEvents(names.Stick);
                }
            }

            foreach (Binding binding in BindingTable.Resolve(action, settings, mode))
            {
                InputEvent? inputEvent = ToEvent(binding);
                if (inputEvent is null)
                {
                    continue;
                }

                if (!InputMap.ActionHasEvent(name, inputEvent))
                {
                    InputMap.ActionAddEvent(name, inputEvent);
                    if (splitAxis)
                    {
                        var names = FlightAxes[action];
                        InputMap.ActionAddEvent(binding.Device == BindingDevice.JoyAxis ? names.Stick : names.Buttons, inputEvent);
                    }
                }
            }

            InputMap.ActionSetDeadzone(name, deadzone);
        }

        // Встроенные ui_* для Control-экранов: физические WASD/стрелки, геймпад и deadzone 0.25.
        EnsureBuiltInNavigation();
    }

    private static void EnsureBuiltInNavigation()
    {
        // ui_accept/ui_cancel: гарантируем клавиатуру и позиционные кнопки геймпада.
        AddIfMissing("ui_accept", new InputEventKey { PhysicalKeycode = Godot.Key.Enter });
        AddIfMissing("ui_accept", new InputEventKey { PhysicalKeycode = Godot.Key.KpEnter });
        AddIfMissing("ui_accept", new InputEventKey { PhysicalKeycode = Godot.Key.Space });
        AddIfMissing("ui_accept", new InputEventJoypadButton { ButtonIndex = JoyButton.A });
        AddIfMissing("ui_cancel", new InputEventKey { PhysicalKeycode = Godot.Key.Escape });
        AddIfMissing("ui_cancel", new InputEventJoypadButton { ButtonIndex = JoyButton.B });

        // ui_up/down/left/right: физические стрелки и WASD (независимость от RU-раскладки).
        AddIfMissing("ui_up", new InputEventKey { PhysicalKeycode = Godot.Key.Up });
        AddIfMissing("ui_up", new InputEventKey { PhysicalKeycode = Godot.Key.W });
        AddIfMissing("ui_down", new InputEventKey { PhysicalKeycode = Godot.Key.Down });
        AddIfMissing("ui_down", new InputEventKey { PhysicalKeycode = Godot.Key.S });
        AddIfMissing("ui_left", new InputEventKey { PhysicalKeycode = Godot.Key.Left });
        AddIfMissing("ui_left", new InputEventKey { PhysicalKeycode = Godot.Key.A });
        AddIfMissing("ui_right", new InputEventKey { PhysicalKeycode = Godot.Key.Right });
        AddIfMissing("ui_right", new InputEventKey { PhysicalKeycode = Godot.Key.D });

        // D-pad и левый стик — во встроенные ui_up/down/left/right, чтобы фокус Control работал с пада.
        AddJoyPadNavigation("ui_up", JoyButton.DpadUp, JoyAxis.LeftY, -1.0f);
        AddJoyPadNavigation("ui_down", JoyButton.DpadDown, JoyAxis.LeftY, 1.0f);
        AddJoyPadNavigation("ui_left", JoyButton.DpadLeft, JoyAxis.LeftX, -1.0f);
        AddJoyPadNavigation("ui_right", JoyButton.DpadRight, JoyAxis.LeftX, 1.0f);

        foreach (string name in new[] { "ui_up", "ui_down", "ui_left", "ui_right" })
        {
            if (InputMap.HasAction(name))
            {
                InputMap.ActionSetDeadzone(name, InputTuning.UiActionDeadzone);
            }
        }
    }

    private static void AddJoyPadNavigation(string action, JoyButton button, JoyAxis axis, float direction)
    {
        AddIfMissing(action, new InputEventJoypadButton { ButtonIndex = button });
        AddIfMissing(action, new InputEventJoypadMotion { Axis = axis, AxisValue = direction });
    }

    private static void AddIfMissing(string action, InputEvent inputEvent)
    {
        if (InputMap.HasAction(action) && !InputMap.ActionHasEvent(action, inputEvent))
        {
            InputMap.ActionAddEvent(action, inputEvent);
        }
    }

    /// <summary>Конвертирует чистую привязку в событие Godot (клавиши — PhysicalKeycode).</summary>
    public static InputEvent? ToEvent(Binding binding)
    {
        switch (binding.Device)
        {
            case BindingDevice.Keyboard:
                return new InputEventKey
                {
                    PhysicalKeycode = ToKey((KeyId)binding.Code),
                    Keycode = Godot.Key.None,
                    ShiftPressed = binding.Shift,
                };

            case BindingDevice.MouseButton:
                return new InputEventMouseButton { ButtonIndex = (MouseButton)binding.Code };

            case BindingDevice.JoyButton:
                return new InputEventJoypadButton { ButtonIndex = (JoyButton)binding.Code };

            case BindingDevice.JoyAxis:
                return new InputEventJoypadMotion
                {
                    Axis = (JoyAxis)binding.Code,
                    AxisValue = binding.Direction < 0 ? -1.0f : 1.0f,
                };

            default:
                return null;
        }
    }

    /// <summary>Маппинг чистого кода клавиши в Godot Key.</summary>
    public static Key ToKey(KeyId key) => key switch
    {
        KeyId.W => Godot.Key.W,
        KeyId.A => Godot.Key.A,
        KeyId.S => Godot.Key.S,
        KeyId.D => Godot.Key.D,
        KeyId.Q => Godot.Key.Q,
        KeyId.E => Godot.Key.E,
        KeyId.J => Godot.Key.J,
        KeyId.N => Godot.Key.N,
        KeyId.T => Godot.Key.T,
        KeyId.F => Godot.Key.F,
        KeyId.G => Godot.Key.G,
        KeyId.L => Godot.Key.L,
        KeyId.R => Godot.Key.R,
        KeyId.M => Godot.Key.M,
        KeyId.C => Godot.Key.C,
        KeyId.H => Godot.Key.H,
        KeyId.X => Godot.Key.X,
        KeyId.Y => Godot.Key.Y,
        KeyId.B => Godot.Key.B,
        KeyId.Z => Godot.Key.Z,
        KeyId.P => Godot.Key.P,
        KeyId.Up => Godot.Key.Up,
        KeyId.Down => Godot.Key.Down,
        KeyId.Left => Godot.Key.Left,
        KeyId.Right => Godot.Key.Right,
        KeyId.Enter => Godot.Key.Enter,
        KeyId.KpEnter => Godot.Key.KpEnter,
        KeyId.Escape => Godot.Key.Escape,
        KeyId.Space => Godot.Key.Space,
        KeyId.Shift => Godot.Key.Shift,
        KeyId.Ctrl => Godot.Key.Ctrl,
        KeyId.Tab => Godot.Key.Tab,
        KeyId.Backspace => Godot.Key.Backspace,
        KeyId.PageUp => Godot.Key.Pageup,
        KeyId.PageDown => Godot.Key.Pagedown,
        KeyId.F1 => Godot.Key.F1,
        KeyId.Key1 => Godot.Key.Key1,
        KeyId.Key2 => Godot.Key.Key2,
        KeyId.Key3 => Godot.Key.Key3,
        KeyId.Key4 => Godot.Key.Key4,
        KeyId.Kp1 => Godot.Key.Kp1,
        KeyId.Kp2 => Godot.Key.Kp2,
        KeyId.Kp3 => Godot.Key.Kp3,
        KeyId.Kp4 => Godot.Key.Kp4,
        KeyId.QuoteLeft => Godot.Key.Quoteleft,
        KeyId.V => Godot.Key.V,
        KeyId.F5 => Godot.Key.F5,
        KeyId.F9 => Godot.Key.F9,
        KeyId.F10 => Godot.Key.F10,
        KeyId.K => Godot.Key.K,
        KeyId.I => Godot.Key.I,
        KeyId.U => Godot.Key.U,
        KeyId.F2 => Godot.Key.F2,
        KeyId.F3 => Godot.Key.F3,
        _ => Godot.Key.None,
    };
}
