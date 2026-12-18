using System;

namespace DarkSpace.Core.Input;

/// <summary>
/// Канонические действия управления Dark Space. Имена действий в Godot InputMap совпадают
/// с <see cref="InputActionNames.ToActionName(InputAction)"/> (snake_case).
/// </summary>
public enum InputAction
{
    // Интерфейс и общие
    UiUp,
    UiDown,
    UiLeft,
    UiRight,
    UiPageUp,
    UiPageDown,
    UiTabPrev,
    UiTabNext,
    UiConfirm,
    UiBack,
    UiPause,
    UiInteract,
    UiRetryNextRun,
    UiRecaptureMouse,
    PaletteOpen,
    GuideToggle,
    EmoteWheel,

    // Полёт
    FlightPitchUp,
    FlightPitchDown,
    FlightYawLeft,
    FlightYawRight,
    FlightRollLeft,
    FlightRollRight,
    /// <summary>Боковая тяга влево в Frontier6DOF.</summary>
    FlightStrafeLeft,
    /// <summary>Боковая тяга вправо в Frontier6DOF.</summary>
    FlightStrafeRight,
    /// <summary>Вертикальная тяга вверх в Frontier6DOF.</summary>
    FlightLiftUp,
    /// <summary>Вертикальная тяга вниз в Frontier6DOF.</summary>
    FlightLiftDown,
    FlightThrustForward,
    FlightThrustBack,
    FlightBoost,
    FlightSupercruise,
    FlightCascade,
    FlightAutonav,
    FlightTargetNext,
    FlightTargetPrev,
    FlightLand,
    FlightDock,
    FlightContext,
    MapToggle,
    FlightMarket,
    FlightBoard,
    FlightRefuel,
    FlightComputer,
    FlightGuide,
    FlightChat,

    // Станция (прогулка)
    MoveForward,
    MoveBack,
    MoveLeft,
    MoveRight,
    Jump,
    Sprint,
    LookLeft,
    LookRight,
    LookUp,
    LookDown,

    // Панели (семантические)
    MissionAbandon,
    MarketBuy,
    MarketSell,
    DialogueChoice1,
    DialogueChoice2,
    DialogueChoice3,
    DialogueChoice4,
    ComputerLoad1,
    ComputerLoad2,
    ComputerLoad3,
    ComputerLoad4,
    ComputerRun,
    ComputerStop,
    GuideBackToList,
    MapSetTarget,

    /// <summary>Быстрый пинг-маркер экипажа в сетевом полёте (открыть колесо пингов).</summary>
    FlightPing,

    /// <summary>Фоторежим в полёте (свободный обзор, фильтры, скриншот).</summary>
    PhotoMode,

    /// <summary>Быстрое сохранение в отдельный слот (только в мирной одиночной ситуации).</summary>
    QuickSave,

    /// <summary>Быстрая загрузка последнего быстрого/свежего сохранения.</summary>
    QuickLoad,

    /// <summary>Прогулка внутри корабля в полёте/доке (выйти из кокпита и вернуться).</summary>
    ShipInterior,

    /// <summary>Личный рюкзак, склад корабля и изготовление предметов.</summary>
    Inventory,

/// <summary>Дневник пилота: летопись, ручные заметки, поиск и сводка смены.</summary>
    Diary,

    /// <summary>Журнал заданий (открыть/закрыть) в хабе станции и в полёте.</summary>
    QuestJournal,

    /// <summary>Переключение вида от первого/третьего лица в прогулке по поверхности.</summary>
    SurfaceView,

    /// <summary>Красться (присед) в прогулке по поверхности: тише, медленнее, ниже камера.</summary>
    SurfaceSneak,

    /// <summary>Включить/выключить покачивание камеры (head bob) в прогулке по поверхности.</summary>
    SurfaceHeadBob,

    /// <summary>Карточка «Что дальше?» и краткая помощь по контексту (клавиатура F2).</summary>
    OnboardingHelp,

    /// <summary>Вид корабля в полёте: кабина (первое лицо) или снаружи (третье лицо).</summary>
    FlightView,
}

/// <summary>Преобразование <see cref="InputAction"/> в имена InputMap и обратно.</summary>
public static class InputActionNames
{
    /// <summary>Возвращает snake_case-имя действия для Godot InputMap.</summary>
    public static string ToActionName(this InputAction action) => action switch
    {
        InputAction.UiUp => "ui_up",
        InputAction.UiDown => "ui_down",
        InputAction.UiLeft => "ui_left",
        InputAction.UiRight => "ui_right",
        InputAction.UiPageUp => "ui_page_up",
        InputAction.UiPageDown => "ui_page_down",
        InputAction.UiTabPrev => "ui_tab_prev",
        InputAction.UiTabNext => "ui_tab_next",
        InputAction.UiConfirm => "ui_confirm",
        InputAction.UiBack => "ui_back",
        InputAction.UiPause => "ui_pause",
        InputAction.UiInteract => "ui_interact",
        InputAction.UiRetryNextRun => "ui_retry_next_run",
        InputAction.UiRecaptureMouse => "ui_recapture_mouse",
        InputAction.PaletteOpen => "palette_open",
        InputAction.GuideToggle => "guide_toggle",
        InputAction.EmoteWheel => "emote_wheel",
        InputAction.FlightPitchUp => "flight_pitch_up",
        InputAction.FlightPitchDown => "flight_pitch_down",
        InputAction.FlightYawLeft => "flight_yaw_left",
        InputAction.FlightYawRight => "flight_yaw_right",
        InputAction.FlightRollLeft => "flight_roll_left",
        InputAction.FlightRollRight => "flight_roll_right",
        InputAction.FlightStrafeLeft => "flight_strafe_left",
        InputAction.FlightStrafeRight => "flight_strafe_right",
        InputAction.FlightLiftUp => "flight_lift_up",
        InputAction.FlightLiftDown => "flight_lift_down",
        InputAction.FlightThrustForward => "flight_thrust_forward",
        InputAction.FlightThrustBack => "flight_thrust_back",
        InputAction.FlightBoost => "flight_boost",
        InputAction.FlightSupercruise => "flight_supercruise",
        InputAction.FlightCascade => "flight_cascade",
        InputAction.FlightAutonav => "flight_autonav",
        InputAction.FlightTargetNext => "flight_target_next",
        InputAction.FlightTargetPrev => "flight_target_prev",
        InputAction.FlightLand => "flight_land",
        InputAction.FlightDock => "flight_dock",
        InputAction.FlightContext => "flight_context",
        InputAction.MapToggle => "map_toggle",
        InputAction.FlightMarket => "flight_market",
        InputAction.FlightBoard => "flight_board",
        InputAction.FlightRefuel => "flight_refuel",
        InputAction.FlightComputer => "flight_computer",
        InputAction.FlightGuide => "flight_guide",
        InputAction.FlightChat => "flight_chat",
        InputAction.MoveForward => "move_forward",
        InputAction.MoveBack => "move_back",
        InputAction.MoveLeft => "move_left",
        InputAction.MoveRight => "move_right",
        InputAction.Jump => "jump",
        InputAction.Sprint => "sprint",
        InputAction.LookLeft => "look_left",
        InputAction.LookRight => "look_right",
        InputAction.LookUp => "look_up",
        InputAction.LookDown => "look_down",
        InputAction.MissionAbandon => "mission_abandon",
        InputAction.MarketBuy => "market_buy",
        InputAction.MarketSell => "market_sell",
        InputAction.DialogueChoice1 => "dialogue_choice_1",
        InputAction.DialogueChoice2 => "dialogue_choice_2",
        InputAction.DialogueChoice3 => "dialogue_choice_3",
        InputAction.DialogueChoice4 => "dialogue_choice_4",
        InputAction.ComputerLoad1 => "computer_load_1",
        InputAction.ComputerLoad2 => "computer_load_2",
        InputAction.ComputerLoad3 => "computer_load_3",
        InputAction.ComputerLoad4 => "computer_load_4",
        InputAction.ComputerRun => "computer_run",
        InputAction.ComputerStop => "computer_stop",
        InputAction.GuideBackToList => "guide_back_to_list",
        InputAction.MapSetTarget => "map_set_target",
        InputAction.FlightPing => "flight_ping",
        InputAction.PhotoMode => "photo_mode",
        InputAction.QuickSave => "quick_save",
        InputAction.QuickLoad => "quick_load",
        InputAction.ShipInterior => "ship_interior",
        InputAction.Inventory => "inventory",
InputAction.Diary => "diary",
        InputAction.QuestJournal => "quest_journal",
        InputAction.SurfaceView => "surface_view",
        InputAction.SurfaceSneak => "surface_sneak",
        InputAction.SurfaceHeadBob => "surface_head_bob",
        InputAction.OnboardingHelp => "onboarding_help",
        InputAction.FlightView => "flight_view",
        _ => action.ToString().ToLowerInvariant(),
    };

    /// <summary>Пытается разобрать snake_case-имя действия.</summary>
    public static bool TryParseActionName(string? name, out InputAction action)
    {
        action = default;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        foreach (InputAction candidate in Enum.GetValues<InputAction>())
        {
            if (string.Equals(candidate.ToActionName(), name, StringComparison.OrdinalIgnoreCase))
            {
                action = candidate;
                return true;
            }
        }

        return false;
    }
}
