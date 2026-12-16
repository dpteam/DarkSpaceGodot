using System;

namespace DarkSpace.Core.Input;

/// <summary>Логические контексты ввода (стек контекстов, вершина определяет мышь и доступные действия).</summary>
public enum InputContext
{
    Transition,
    Menu,
    MenuModal,
    Intro,
    StationRoam,
    StationModal,
    StationLaunch,
    Flight,
    FlightLanding,
    FlightModal,
    GuideModal,
    Palette,
    Summary,
    Pause,

    /// <summary>Фоторежим полёта: свободная камера, фильтры, скриншот (мышь захвачена для обзора).</summary>
    PhotoMode,

    /// <summary>Прогулка внутри корабля: ходьба/бег/прыжок, обзор мышью, взаимодействие (мышь захвачена).</summary>
    ShipInterior,
}

/// <summary>Устройство для подсказок/глифов.</summary>
public enum InputDeviceKind
{
    KeyboardMouse,
    GamepadXbox,
    GamepadPlayStation,
    GamepadGeneric,
}

/// <summary>Пользовательский выбор раскладки подсказок.</summary>
public enum HintLayout
{
    Auto,
    Keyboard,
    Xbox,
    PlayStation,
}

/// <summary>Раскладка стиков полёта (задел Phase 4).</summary>
public enum FlightStickLayout
{
    PitchYawRoll,
    PitchRollYaw,
}

/// <summary>Режим указателя, производный от контекста (без зависимости от Godot).</summary>
public enum PointerMode
{
    Visible,
    Captured,
}

/// <summary>Вспомогательные проверки контекстов.</summary>
public static class InputContextRules
{
    /// <summary>Является ли контекст модальным (перехватывает ввод у нижних слоёв).</summary>
    public static bool IsModal(this InputContext context) => context switch
    {
        InputContext.MenuModal or InputContext.StationModal or InputContext.FlightModal
            or InputContext.GuideModal or InputContext.Palette or InputContext.Summary
            or InputContext.Pause or InputContext.PhotoMode => true,
        _ => false,
    };

    /// <summary>Требует ли контекст захвата мыши.</summary>
    public static PointerMode PointerModeFor(this InputContext context) => context switch
    {
        InputContext.StationRoam or InputContext.Flight or InputContext.FlightLanding
            or InputContext.PhotoMode or InputContext.ShipInterior => PointerMode.Captured,
        _ => PointerMode.Visible,
    };

    /// <summary>Приоритет контекста (больше — выше); используется в чистых проверках разрешения.</summary>
    public static int Priority(this InputContext context) => context switch
    {
        InputContext.Transition => 0,
        InputContext.Menu => 1,
        InputContext.Intro or InputContext.StationLaunch => 2,
        InputContext.StationRoam => 3,
        InputContext.Flight => 4,
        InputContext.ShipInterior => 4,
        InputContext.FlightLanding => 5,
        InputContext.GuideModal or InputContext.StationModal or InputContext.FlightModal => 6,
        InputContext.Palette => 7,
        InputContext.Summary => 8,
        InputContext.Pause => 9,
        InputContext.PhotoMode => 10,
        InputContext.MenuModal => 6,
        _ => 0,
    };
}
