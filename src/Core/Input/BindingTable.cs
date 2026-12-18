using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Input;

/// <summary>
/// Единая таблица привязок по умолчанию для клавиатуры+мыши и геймпадов (Xbox/PlayStation),
/// разрешение override-привязок из настроек и проверка целостности таблицы.
/// </summary>
public static class BindingTable
{
    private static readonly Dictionary<InputAction, Binding[]> KeyboardDefaults = BuildKeyboardDefaults();
    private static readonly Dictionary<InputAction, Binding[]> PadDefaults = BuildPadDefaults();

    /// <summary>Мёртвая зона триггеров (LT/RT).</summary>
    public const float TriggerDeadzone = InputTuning.TriggerActionDeadzone;

    /// <summary>Мёртвая зона стиков (LS/RS).</summary>
    public const float StickDeadzone = InputTuning.StickActionDeadzone;

    /// <summary>Порог отпускания триггера (антидребезг на нуле).</summary>
    public const float TriggerReleasedEpsilon = 0.02f;

    /// <summary>Зарезервированные действия (есть в словаре, но без привязок до появления механики).</summary>
    public static bool IsReserved(InputAction action) => action == InputAction.FlightBoost;

    /// <summary>Действия, у которых по плану нет клавиатурной привязки (только геймпад/резерв).</summary>
    public static bool IsPadOnlyAction(InputAction action) => action is InputAction.LookLeft or InputAction.LookRight
        or InputAction.LookUp or InputAction.LookDown or InputAction.FlightContext or InputAction.FlightBoost
        or InputAction.FlightTargetPrev or InputAction.UiRecaptureMouse;

    /// <summary>Все привязки действия по умолчанию (клавиатура+мышь и геймпад) без override.</summary>
    public static IReadOnlyList<Binding> GetAllDefaults(InputAction action)
    {
        var result = new List<Binding>();
        if (KeyboardDefaults.TryGetValue(action, out Binding[]? keyboard))
        {
            result.AddRange(keyboard);
        }

        if (PadDefaults.TryGetValue(action, out Binding[]? pad))
        {
            result.AddRange(pad);
        }

        return result;
    }

    /// <summary>Привязки действия по умолчанию для конкретного типа устройства.</summary>
    public static IReadOnlyList<Binding> GetDeviceDefaults(InputDeviceKind device, InputAction action)
    {
        bool pad = device is not InputDeviceKind.KeyboardMouse;
        if (pad)
        {
            return PadDefaults.TryGetValue(action, out Binding[]? padBindings) ? padBindings : Array.Empty<Binding>();
        }

        return KeyboardDefaults.TryGetValue(action, out Binding[]? keyboard) ? keyboard : Array.Empty<Binding>();
    }

    /// <summary>Оси, у которых кривая отклика применяется только к стику, отдельно от кнопок.</summary>
    public static bool IsFlightAxis(InputAction action) => action is
        InputAction.FlightPitchUp or InputAction.FlightPitchDown or InputAction.FlightYawLeft or InputAction.FlightYawRight
        or InputAction.FlightRollLeft or InputAction.FlightRollRight or InputAction.FlightStrafeLeft
        or InputAction.FlightStrafeRight or InputAction.FlightLiftUp or InputAction.FlightLiftDown;

    /// <summary>
    /// В текущей сессии стрелки и правый стик отвечают либо за поворот, либо за поперечную тягу.
    /// Выбор профиля следующей игры в настройках не меняет активную раскладку.
    /// </summary>
    public static IReadOnlyList<Binding> Resolve(InputAction action, ControlsSettings? settings, FlightMode mode)
    {
        if (mode != FlightMode.Newtonian)
        {
            return action is InputAction.FlightStrafeLeft or InputAction.FlightStrafeRight
                or InputAction.FlightLiftUp or InputAction.FlightLiftDown
                ? Array.Empty<Binding>() : Resolve(action, settings);
        }

        var bindings = Resolve(action, settings);
        if (action is not (InputAction.FlightPitchUp or InputAction.FlightPitchDown
            or InputAction.FlightRollLeft or InputAction.FlightRollRight))
        {
            return bindings;
        }

        var rotation = new List<Binding>(bindings);
        rotation.RemoveAll(b =>
            (b.Device == BindingDevice.Keyboard && (KeyId)b.Code is KeyId.Up or KeyId.Down or KeyId.Left or KeyId.Right)
            || (b.Device == BindingDevice.JoyAxis && (JoyAxisId)b.Code is JoyAxisId.RightX or JoyAxisId.RightY));
        return rotation;
    }

    /// <summary>
    /// Итоговые привязки действия для InputMap: override из настроек (если задан) заменяет
    /// дефолты того же семейства устройств, не ломая второе семейство.
    /// </summary>
    public static IReadOnlyList<Binding> Resolve(InputAction action, ControlsSettings? settings)
    {
        Binding[]? overrideBindings = null;
        if (settings?.Bindings is not null)
        {
            string name = action.ToActionName();
            if (!settings.Bindings.TryGetValue(name, out overrideBindings))
            {
                foreach (KeyValuePair<string, Binding[]> pair in settings.Bindings)
                {
                    if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
                    {
                        overrideBindings = pair.Value;
                        break;
                    }
                }
            }
        }

        if (overrideBindings is null || overrideBindings.Length == 0)
        {
            return GetAllDefaults(action);
        }

        var result = new List<Binding>();
        bool hasKbOverride = false;
        bool hasPadOverride = false;
        foreach (Binding binding in overrideBindings)
        {
            bool isPad = binding.Device is BindingDevice.JoyButton or BindingDevice.JoyAxis;
            hasKbOverride |= !isPad;
            hasPadOverride |= isPad;
        }

        if (!hasKbOverride && KeyboardDefaults.TryGetValue(action, out Binding[]? keyboard))
        {
            result.AddRange(keyboard);
        }

        if (!hasPadOverride && PadDefaults.TryGetValue(action, out Binding[]? pad))
        {
            result.AddRange(pad);
        }

        result.AddRange(overrideBindings);
        return result;
    }

    /// <summary>Мёртвая зона действия для InputMap (стик/триггер/цифровое).</summary>
    public static float ActionDeadzone(InputAction action)
    {
        if (action is InputAction.UiUp or InputAction.UiDown or InputAction.UiLeft or InputAction.UiRight
            or InputAction.UiPageUp or InputAction.UiPageDown)
        {
            return InputTuning.UiActionDeadzone;
        }

        bool hasAxis = false;
        bool hasTrigger = false;
        bool hasStick = false;
        foreach (Binding binding in GetAllDefaults(action))
        {
            if (binding.Device != BindingDevice.JoyAxis)
            {
                continue;
            }

            hasAxis = true;
            JoyAxisId axis = (JoyAxisId)binding.Code;
            if (axis is JoyAxisId.TriggerLeft or JoyAxisId.TriggerRight)
            {
                hasTrigger = true;
            }
            else
            {
                hasStick = true;
            }
        }

        if (hasTrigger)
        {
            return TriggerDeadzone;
        }

        if (hasStick)
        {
            return StickDeadzone;
        }

        return hasAxis ? StickDeadzone : InputTuning.DigitalActionDeadzone;
    }

    /// <summary>Ищет конфликт привязки с другими действиями того же устройства (задел переназначения).</summary>
    /// <remarks>
    /// Учитываются только действия, которые вообще могут быть активны в одном и том же контексте
    /// ввода: Z — вид прогулки на поверхности и вид корабля в полёте, это не конфликт. Иначе
    /// переназначение предупреждало бы о «пересечении» кнопок из взаимоисключающих экранов.
    /// </remarks>
    public static InputAction? FindConflict(InputAction action, Binding binding, ControlsSettings? settings = null)
    {
        foreach (InputAction other in Enum.GetValues<InputAction>())
        {
            if (other == action || !ContextsOverlap(action, other))
            {
                continue;
            }

            foreach (Binding candidate in Resolve(other, settings))
            {
                if (candidate.Device == binding.Device
                    && candidate.Code == binding.Code
                    && candidate.Direction == binding.Direction
                    && candidate.Shift == binding.Shift)
                {
                    return other;
                }
            }
        }

        return null;
    }

    /// <summary>Могут ли два действия быть доступны в одном контексте ввода (хотя бы одном).</summary>
    /// <remarks>
    /// Если действие не объявлено ни в одном контексте (например, читается вручную в прогулке),
    /// пересечение считается возможным: консервативно показываем конфликт, а не прячем его.
    /// </remarks>
    private static bool ContextsOverlap(InputAction first, InputAction second)
    {
        bool firstKnown = false;
        bool secondKnown = false;
        foreach (InputContext context in Enum.GetValues<InputContext>())
        {
            bool firstAllowed = ContextResolver.IsActionAllowed(context, first);
            bool secondAllowed = ContextResolver.IsActionAllowed(context, second);
            firstKnown |= firstAllowed;
            secondKnown |= secondAllowed;
            if (firstAllowed && secondAllowed)
            {
                return true;
            }
        }

        return !firstKnown || !secondKnown;
    }

    /// <summary>Проверяет таблицу привязок: физические коды, отсутствие дублей, полноту.</summary>
    public static IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            IReadOnlyList<Binding> all = GetAllDefaults(action);
            if (IsReserved(action))
            {
                if (all.Count != 0)
                {
                    errors.Add($"{action}: зарезервированное действие не должно иметь привязок.");
                }

                continue;
            }

            if (all.Count == 0)
            {
                errors.Add($"{action}: нет ни одной привязки.");
                continue;
            }

            bool hasKeyboard = false;
            var seen = new HashSet<(BindingDevice, int, sbyte, bool)>();
            foreach (Binding binding in all)
            {
                if (binding.Device == BindingDevice.Keyboard)
                {
                    hasKeyboard = true;
                    if (!binding.IsPhysical)
                    {
                        errors.Add($"{action}: клавиша {binding.Code} должна быть физической (PhysicalKeycode).");
                    }
                }

                var key = (binding.Device, binding.Code, binding.Direction, binding.Shift);
                if (!seen.Add(key))
                {
                    errors.Add($"{action}: дубль привязки {binding.Device} #{binding.Code}.");
                }
            }

            if (!hasKeyboard && !IsPadOnlyAction(action))
            {
                errors.Add($"{action}: нет клавиатурной привязки.");
            }
        }

        return errors;
    }

    private static Dictionary<InputAction, Binding[]> BuildKeyboardDefaults()
    {
        var map = new Dictionary<InputAction, Binding[]>();
        void Add(InputAction action, params Binding[] bindings) => map[action] = bindings;

        // Интерфейс
        Add(InputAction.UiUp, Binding.Key(KeyId.Up), Binding.Key(KeyId.W));
        Add(InputAction.UiDown, Binding.Key(KeyId.Down), Binding.Key(KeyId.S));
        Add(InputAction.UiLeft, Binding.Key(KeyId.Left), Binding.Key(KeyId.A));
        Add(InputAction.UiRight, Binding.Key(KeyId.Right), Binding.Key(KeyId.D));
        Add(InputAction.UiPageUp, Binding.Key(KeyId.PageUp));
        Add(InputAction.UiPageDown, Binding.Key(KeyId.PageDown));
        Add(InputAction.UiTabPrev, Binding.Key(KeyId.Tab, shift: true));
        Add(InputAction.UiTabNext, Binding.Key(KeyId.Tab));
        Add(InputAction.UiConfirm, Binding.Key(KeyId.Enter), Binding.Key(KeyId.KpEnter), Binding.Key(KeyId.Space));
        Add(InputAction.UiBack, Binding.Key(KeyId.Escape));
        Add(InputAction.UiPause, Binding.Key(KeyId.Escape));
        Add(InputAction.UiInteract, Binding.Key(KeyId.E), Binding.Key(KeyId.Enter), Binding.Key(KeyId.KpEnter));
        Add(InputAction.UiRetryNextRun, Binding.Key(KeyId.Enter), Binding.Key(KeyId.KpEnter));
        Add(InputAction.UiRecaptureMouse, Binding.Mouse(MouseButtonId.Left));
        Add(InputAction.PaletteOpen, Binding.Key(KeyId.QuoteLeft));
        Add(InputAction.GuideToggle, Binding.Key(KeyId.H), Binding.Key(KeyId.F1));
        Add(InputAction.EmoteWheel, Binding.Key(KeyId.V));
        Add(InputAction.FlightPing, Binding.Key(KeyId.P));
        Add(InputAction.PhotoMode, Binding.Key(KeyId.F10));
        // F5/F9 — быстрое сохранение/загрузка; фоторежим переехал на F10, чтобы F9 был однозначным.
        Add(InputAction.QuickSave, Binding.Key(KeyId.F5));
        Add(InputAction.QuickLoad, Binding.Key(KeyId.F9));
        Add(InputAction.ShipInterior, Binding.Key(KeyId.K));
        Add(InputAction.Inventory, Binding.Key(KeyId.I));
// U — дневник пилота: доступен в полёте, хабе, паузе и на бортовом ПК (см. DiaryPanel).
        Add(InputAction.Diary, Binding.Key(KeyId.U));
        // F3 — журнал заданий (свободная клавиша: F1/H путеводитель, F2 «что дальше», F5/F9 сейвы, F10 фото).
        Add(InputAction.QuestJournal, Binding.Key(KeyId.F3));
        // Поверхность планеты: Z — вид, Ctrl — красться, B — покачивание камеры (B занят только рынком/доской).
        Add(InputAction.SurfaceView, Binding.Key(KeyId.Z));
        Add(InputAction.SurfaceSneak, Binding.Key(KeyId.Ctrl));
        Add(InputAction.SurfaceHeadBob, Binding.Key(KeyId.B));
        // F2 — карточка «Что дальше?»/краткая помощь (на геймпаде отдельной свободной кнопки нет:
        // подсказка показывается автоматически, а полный путеводитель открывается по Y/View).
        Add(InputAction.OnboardingHelp, Binding.Key(KeyId.F2));
        // Вид корабля в полёте: Z свободна в полёте (на поверхности Z — вид прогулки, контексты
        // не пересекаются). На геймпаде все позиционные кнопки заняты, поэтому вид корабля висит
        // на Share/Create (Misc1) — отдельной кнопке, которая не отнимает чат/пинг/прогулку.
        Add(InputAction.FlightView, Binding.Key(KeyId.Z));

        // Полёт
        Add(InputAction.FlightPitchUp, Binding.Key(KeyId.W), Binding.Key(KeyId.Up));
        Add(InputAction.FlightPitchDown, Binding.Key(KeyId.S), Binding.Key(KeyId.Down));
        Add(InputAction.FlightYawLeft, Binding.Key(KeyId.Q));
        Add(InputAction.FlightYawRight, Binding.Key(KeyId.E));
        Add(InputAction.FlightRollLeft, Binding.Key(KeyId.A), Binding.Key(KeyId.Left));
        Add(InputAction.FlightRollRight, Binding.Key(KeyId.D), Binding.Key(KeyId.Right));
        Add(InputAction.FlightStrafeLeft, Binding.Key(KeyId.Left));
        Add(InputAction.FlightStrafeRight, Binding.Key(KeyId.Right));
        Add(InputAction.FlightLiftUp, Binding.Key(KeyId.Up));
        Add(InputAction.FlightLiftDown, Binding.Key(KeyId.Down));
        Add(InputAction.FlightThrustForward, Binding.Key(KeyId.Shift), Binding.Key(KeyId.Space));
        Add(InputAction.FlightThrustBack, Binding.Key(KeyId.Ctrl));
        Add(InputAction.FlightSupercruise, Binding.Key(KeyId.X));
        Add(InputAction.FlightCascade, Binding.Key(KeyId.J));
        Add(InputAction.FlightAutonav, Binding.Key(KeyId.N));
        Add(InputAction.FlightTargetNext, Binding.Key(KeyId.T));
        Add(InputAction.FlightLand, Binding.Key(KeyId.F));
        Add(InputAction.FlightDock, Binding.Key(KeyId.G));
        Add(InputAction.MapToggle, Binding.Key(KeyId.Tab));
        Add(InputAction.FlightMarket, Binding.Key(KeyId.M));
        Add(InputAction.FlightBoard, Binding.Key(KeyId.L));
        Add(InputAction.FlightRefuel, Binding.Key(KeyId.R));
        Add(InputAction.FlightComputer, Binding.Key(KeyId.C));
        Add(InputAction.FlightGuide, Binding.Key(KeyId.H), Binding.Key(KeyId.F1));
        Add(InputAction.FlightChat, Binding.Key(KeyId.Y));

        // Станция
        Add(InputAction.MoveForward, Binding.Key(KeyId.W), Binding.Key(KeyId.Up));
        Add(InputAction.MoveBack, Binding.Key(KeyId.S), Binding.Key(KeyId.Down));
        Add(InputAction.MoveLeft, Binding.Key(KeyId.A), Binding.Key(KeyId.Left));
        Add(InputAction.MoveRight, Binding.Key(KeyId.D), Binding.Key(KeyId.Right));
        Add(InputAction.Jump, Binding.Key(KeyId.Space));
        Add(InputAction.Sprint, Binding.Key(KeyId.Shift));

        // Панели
        Add(InputAction.MissionAbandon, Binding.Key(KeyId.X));
        Add(InputAction.MarketBuy, Binding.Key(KeyId.B));
        Add(InputAction.MarketSell, Binding.Key(KeyId.N));
        Add(InputAction.DialogueChoice1, Binding.Key(KeyId.Key1), Binding.Key(KeyId.Kp1));
        Add(InputAction.DialogueChoice2, Binding.Key(KeyId.Key2), Binding.Key(KeyId.Kp2));
        Add(InputAction.DialogueChoice3, Binding.Key(KeyId.Key3), Binding.Key(KeyId.Kp3));
        Add(InputAction.DialogueChoice4, Binding.Key(KeyId.Key4), Binding.Key(KeyId.Kp4));
        Add(InputAction.ComputerLoad1, Binding.Key(KeyId.Key1), Binding.Key(KeyId.Kp1));
        Add(InputAction.ComputerLoad2, Binding.Key(KeyId.Key2), Binding.Key(KeyId.Kp2));
        Add(InputAction.ComputerLoad3, Binding.Key(KeyId.Key3), Binding.Key(KeyId.Kp3));
        Add(InputAction.ComputerLoad4, Binding.Key(KeyId.Key4), Binding.Key(KeyId.Kp4));
        Add(InputAction.ComputerRun, Binding.Key(KeyId.R));
        Add(InputAction.ComputerStop, Binding.Key(KeyId.S));
        Add(InputAction.GuideBackToList, Binding.Key(KeyId.Left), Binding.Key(KeyId.Backspace));
        Add(InputAction.MapSetTarget, Binding.Key(KeyId.T));
        return map;
    }

    private static Dictionary<InputAction, Binding[]> BuildPadDefaults()
    {
        var map = new Dictionary<InputAction, Binding[]>();
        void Add(InputAction action, params Binding[] bindings) => map[action] = bindings;
        const float stick = InputTuning.StickActionDeadzone;
        const float trigger = InputTuning.TriggerActionDeadzone;

        // Интерфейс
        Add(
            InputAction.UiUp,
            Binding.Joy(JoyButtonId.DpadUp),
            Binding.Axis(JoyAxisId.LeftY, -1, stick));
        Add(
            InputAction.UiDown,
            Binding.Joy(JoyButtonId.DpadDown),
            Binding.Axis(JoyAxisId.LeftY, 1, stick));
        Add(
            InputAction.UiLeft,
            Binding.Joy(JoyButtonId.DpadLeft),
            Binding.Axis(JoyAxisId.LeftX, -1, stick));
        Add(
            InputAction.UiRight,
            Binding.Joy(JoyButtonId.DpadRight),
            Binding.Axis(JoyAxisId.LeftX, 1, stick));
        Add(InputAction.UiPageUp, Binding.Axis(JoyAxisId.TriggerLeft, 1, trigger));
        Add(InputAction.UiPageDown, Binding.Axis(JoyAxisId.TriggerRight, 1, trigger));
        Add(InputAction.UiTabPrev, Binding.Joy(JoyButtonId.LeftShoulder));
        Add(InputAction.UiTabNext, Binding.Joy(JoyButtonId.RightShoulder));
        Add(InputAction.UiConfirm, Binding.Joy(JoyButtonId.A));
        Add(InputAction.UiBack, Binding.Joy(JoyButtonId.B));
        Add(InputAction.UiPause, Binding.Joy(JoyButtonId.B), Binding.Joy(JoyButtonId.Start));
        Add(InputAction.UiInteract, Binding.Joy(JoyButtonId.A));
        Add(InputAction.UiRetryNextRun, Binding.Joy(JoyButtonId.A));
        Add(InputAction.UiRecaptureMouse, Binding.Joy(JoyButtonId.A));
        Add(InputAction.PaletteOpen, Binding.Joy(JoyButtonId.Back));
        Add(InputAction.GuideToggle, Binding.Joy(JoyButtonId.Y));
        Add(InputAction.FlightPing, Binding.Joy(JoyButtonId.Guide));
        // L3 свободна в полёте (в прогулке по станции/кораблю — бег); прогулка по кораблю доступна только из Flight.
        Add(InputAction.ShipInterior, Binding.Joy(JoyButtonId.LeftStick));
        // Поверхность планеты: R3 — вид (чат доступен только в полёте/сети), D-вниз — красться.
        Add(InputAction.SurfaceView, Binding.Joy(JoyButtonId.RightStick));
        Add(InputAction.SurfaceSneak, Binding.Joy(JoyButtonId.DpadDown));
        // Вид корабля в полёте: Share/Create не занят другими действиями (чат — R3, пинг — Guide).
        Add(InputAction.FlightView, Binding.Joy(JoyButtonId.Misc1));

        // Полёт
        Add(InputAction.FlightPitchUp, Binding.Axis(JoyAxisId.LeftY, -1, stick));
        Add(InputAction.FlightPitchDown, Binding.Axis(JoyAxisId.LeftY, 1, stick));
        Add(InputAction.FlightYawLeft, Binding.Axis(JoyAxisId.LeftX, -1, stick));
        Add(InputAction.FlightYawRight, Binding.Axis(JoyAxisId.LeftX, 1, stick));
        Add(
            InputAction.FlightRollLeft,
            Binding.Axis(JoyAxisId.RightX, -1, stick),
            Binding.Joy(JoyButtonId.LeftShoulder));
        Add(
            InputAction.FlightRollRight,
            Binding.Axis(JoyAxisId.RightX, 1, stick),
            Binding.Joy(JoyButtonId.RightShoulder));
        Add(InputAction.FlightThrustForward, Binding.Axis(JoyAxisId.TriggerRight, 1, trigger));
        Add(InputAction.FlightStrafeLeft, Binding.Axis(JoyAxisId.RightX, -1, stick));
        Add(InputAction.FlightStrafeRight, Binding.Axis(JoyAxisId.RightX, 1, stick));
        Add(InputAction.FlightLiftUp, Binding.Axis(JoyAxisId.RightY, -1, stick));
        Add(InputAction.FlightLiftDown, Binding.Axis(JoyAxisId.RightY, 1, stick));
        Add(InputAction.FlightThrustBack, Binding.Axis(JoyAxisId.TriggerLeft, 1, trigger));
        Add(InputAction.FlightSupercruise, Binding.Joy(JoyButtonId.X));
        Add(InputAction.FlightCascade, Binding.Joy(JoyButtonId.Y));
        Add(InputAction.FlightAutonav, Binding.Joy(JoyButtonId.DpadLeft));
        Add(InputAction.FlightTargetNext, Binding.Joy(JoyButtonId.DpadUp));
        Add(InputAction.FlightTargetPrev, Binding.Joy(JoyButtonId.DpadDown));
        Add(InputAction.MapToggle, Binding.Joy(JoyButtonId.DpadRight));
        Add(InputAction.FlightContext, Binding.Joy(JoyButtonId.A));
        Add(InputAction.FlightChat, Binding.Joy(JoyButtonId.RightStick));

        // Станция
        Add(InputAction.MoveForward, Binding.Axis(JoyAxisId.LeftY, -1, stick));
        Add(InputAction.MoveBack, Binding.Axis(JoyAxisId.LeftY, 1, stick));
        Add(InputAction.MoveLeft, Binding.Axis(JoyAxisId.LeftX, -1, stick));
        Add(InputAction.MoveRight, Binding.Axis(JoyAxisId.LeftX, 1, stick));
        Add(InputAction.Sprint, Binding.Joy(JoyButtonId.LeftShoulder), Binding.Joy(JoyButtonId.LeftStick));
        Add(InputAction.LookLeft, Binding.Axis(JoyAxisId.RightX, -1, stick));
        Add(InputAction.LookRight, Binding.Axis(JoyAxisId.RightX, 1, stick));
        Add(InputAction.LookUp, Binding.Axis(JoyAxisId.RightY, -1, stick));
        Add(InputAction.LookDown, Binding.Axis(JoyAxisId.RightY, 1, stick));

        // Панели
        Add(InputAction.MissionAbandon, Binding.Joy(JoyButtonId.X));
        Add(InputAction.MarketBuy, Binding.Joy(JoyButtonId.A));
        Add(InputAction.MarketSell, Binding.Joy(JoyButtonId.X));
        Add(InputAction.ComputerRun, Binding.Joy(JoyButtonId.X));
        Add(InputAction.ComputerStop, Binding.Joy(JoyButtonId.Y));
        Add(InputAction.GuideBackToList, Binding.Joy(JoyButtonId.B));
        Add(InputAction.MapSetTarget, Binding.Joy(JoyButtonId.A));
        return map;
    }
}
