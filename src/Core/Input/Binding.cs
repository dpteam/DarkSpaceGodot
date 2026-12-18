namespace DarkSpace.Core.Input;

/// <summary>Тип устройства привязки (без Godot-типов; адаптер маппит коды в Key/JoyButton/JoyAxis).</summary>
public enum BindingDevice
{
    Keyboard,
    MouseButton,
    MouseMotionAxis,
    JoyButton,
    JoyAxis,
}

/// <summary>Физические клавиши, используемые привязками (не зависят от раскладки).</summary>
public enum KeyId
{
    None = 0,
    W,
    A,
    S,
    D,
    Q,
    E,
    J,
    N,
    T,
    F,
    G,
    L,
    R,
    M,
    C,
    H,
    X,
    Y,
    B,
    Z,
    P,
    Up,
    Down,
    Left,
    Right,
    Enter,
    KpEnter,
    Escape,
    Space,
    Shift,
    Ctrl,
    Tab,
    Backspace,
    PageUp,
    PageDown,
    F1,
    Key1,
    Key2,
    Key3,
    Key4,
    Kp1,
    Kp2,
    Kp3,
    Kp4,
    QuoteLeft,
    V,
    F5,
    F9,
    F10,
    K,
    I,
    U,
    F2,
    F3,
}

/// <summary>Кнопки мыши.</summary>
public enum MouseButtonId
{
    Left = 1,
    Right = 2,
    Middle = 3,
}

/// <summary>Кнопки геймпада (позиции Godot JoyButton: Xbox A/B/X/Y, D-pad, бамперы, View/Start).</summary>
public enum JoyButtonId
{
    A = 0,
    B = 1,
    X = 2,
    Y = 3,
    Back = 4,
    Guide = 5,
    Start = 6,
    LeftStick = 7,
    RightStick = 8,
    LeftShoulder = 9,
    RightShoulder = 10,
    DpadUp = 11,
    DpadDown = 12,
    DpadLeft = 13,
    DpadRight = 14,

    /// <summary>Share/Create (Xbox Share, DualSense Create, Switch Capture): свободная кнопка под вид корабля.</summary>
    Misc1 = 15,
}

/// <summary>Оси геймпада (позиции Godot JoyAxis).</summary>
public enum JoyAxisId
{
    LeftX = 0,
    LeftY = 1,
    RightX = 2,
    RightY = 3,
    TriggerLeft = 4,
    TriggerRight = 5,
}

/// <summary>
/// Одна привязка действия к устройству. Для осей <see cref="Direction"/> задаёт знак
/// (стик вверх = −1 по Y, триггер = +1), <see cref="AxisDeadzone"/> — локальный порог.
/// </summary>
public readonly record struct Binding(
    BindingDevice Device,
    int Code,
    sbyte Direction = 1,
    float AxisDeadzone = 0f,
    bool IsPhysical = false,
    bool Shift = false)
{
    /// <summary>Цифровая клавиша (всегда физический код).</summary>
    public static Binding Key(KeyId key, bool shift = false) =>
        new(BindingDevice.Keyboard, (int)key, 1, 0f, true, shift);

    /// <summary>Кнопка мыши.</summary>
    public static Binding Mouse(MouseButtonId button) => new(BindingDevice.MouseButton, (int)button);

    /// <summary>Кнопка геймпада.</summary>
    public static Binding Joy(JoyButtonId button) => new(BindingDevice.JoyButton, (int)button);

    /// <summary>Ось геймпада с направлением и мёртвой зоной.</summary>
    public static Binding Axis(JoyAxisId axis, sbyte direction, float deadzone) =>
        new(BindingDevice.JoyAxis, (int)axis, direction, deadzone);
}

/// <summary>Именованные константы раскладки и таймингов ввода (без «магических» чисел).</summary>
public static class InputTuning
{
    /// <summary>Мёртвая зона стиков в InputMap (шумовой пол).</summary>
    public const float StickActionDeadzone = 0.15f;

    /// <summary>Мёртвая зона триггеров в InputMap.</summary>
    public const float TriggerActionDeadzone = 0.25f;

    /// <summary>Мёртвая зона цифровых действий в InputMap.</summary>
    public const float DigitalActionDeadzone = 0.5f;

    /// <summary>Мёртвая зона встроенных ui_* для стика (порог в Godot).</summary>
    public const float UiActionDeadzone = 0.25f;

    /// <summary>Задержка автоповтора списка на геймпаде, секунды.</summary>
    public const float RepeatDelaySeconds = 0.35f;

    /// <summary>Шаг автоповтора списка на геймпаде, секунды.</summary>
    public const float RepeatRateSeconds = 0.09f;

    /// <summary>Длительность удержания для подтверждения опасного действия, секунды.</summary>
    public const float HoldSeconds = 0.6f;

    /// <summary>Порог аналогового ввода, при котором считается, что пользователь взял геймпад.</summary>
    public const float DeviceSwitchAxisThreshold = 0.5f;
}
