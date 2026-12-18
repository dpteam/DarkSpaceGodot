using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Input;

/// <summary>
/// Единый источник глифов и строк подсказок под устройство (клавиатура/мышь, Xbox, PlayStation)
/// и контекст. Никаких захардкоженных «W/S — …» в панелях и HUD: всё строится здесь.
/// </summary>
public static class PromptFormatter
{
    private static readonly Dictionary<string, InputAction> Tokens = BuildTokens();

    /// <summary>Является ли устройство геймпадом.</summary>
    public static bool IsGamepad(InputDeviceKind device) => device != InputDeviceKind.KeyboardMouse;

    /// <summary>Глиф действия для подсказки: клавиатура «[E]», Xbox «(A)», PS «✕» (или ASCII-fallback).</summary>
    public static string Prompt(InputAction action, InputDeviceKind device, bool asciiOnly = false)
    {
        string glyph = Glyph(action, device, asciiOnly);
        if (device == InputDeviceKind.KeyboardMouse)
        {
            return "[" + glyph + "]";
        }

        if (device == InputDeviceKind.GamepadPlayStation)
        {
            return asciiOnly ? "[" + glyph + "]" : glyph;
        }

        return "(" + glyph + ")";
    }

    /// <summary>Глиф без обёртки (для клавиши-бокса промпта или компактных строк).</summary>
    public static string Glyph(InputAction action, InputDeviceKind device, bool asciiOnly = false)
    {
        if (IsGamepad(device) && action is InputAction.FlightStrafeLeft or InputAction.FlightStrafeRight
            or InputAction.FlightLiftUp or InputAction.FlightLiftDown)
        {
            return "RS";
        }

        if (IsGamepad(device) && action == InputAction.Diary)
        {
            // Прямой кнопки дневника на геймпаде нет: вход через паузу, поэтому глиф пустой.
            return asciiOnly ? "--" : "—";
        }

        if (device == InputDeviceKind.KeyboardMouse)
        {
            return action switch
            {
                InputAction.UiUp => "↑",
                InputAction.UiDown => "↓",
                InputAction.UiLeft => "←",
                InputAction.UiRight => "→",
                InputAction.UiPageUp => "PgUp",
                InputAction.UiPageDown => "PgDn",
                InputAction.UiTabPrev => "Shift+Tab",
                InputAction.UiTabNext => "Tab",
                InputAction.UiConfirm => "Enter",
                InputAction.UiBack => "Esc",
                InputAction.UiPause => "Esc",
                InputAction.UiInteract => "E",
                InputAction.UiRetryNextRun => "Enter",
                InputAction.UiRecaptureMouse => "ЛКМ",
                InputAction.PaletteOpen => "`",
                InputAction.GuideToggle => "H",
                InputAction.EmoteWheel => "V",
                InputAction.FlightPing => "P",
                InputAction.PhotoMode => "F10",
                InputAction.QuickSave => "F5",
                InputAction.QuickLoad => "F9",
                InputAction.ShipInterior => "K",
                InputAction.Inventory => "I",
                InputAction.Diary => "U",
                InputAction.QuestJournal => "F3",
                InputAction.SurfaceView => "Z",
                InputAction.SurfaceSneak => "Ctrl",
                InputAction.SurfaceHeadBob => "B",
                InputAction.OnboardingHelp => "F2",
                InputAction.FlightView => "Z",
                InputAction.FlightPitchUp => "W",
                InputAction.FlightPitchDown => "S",
                InputAction.FlightYawLeft => "Q",
                InputAction.FlightYawRight => "E",
                InputAction.FlightRollLeft => "A",
                InputAction.FlightRollRight => "D",
                InputAction.FlightStrafeLeft => "←",
                InputAction.FlightStrafeRight => "→",
                InputAction.FlightLiftUp => "↑",
                InputAction.FlightLiftDown => "↓",
                InputAction.FlightThrustForward => "Shift",
                InputAction.FlightThrustBack => "Ctrl",
                InputAction.FlightBoost => "—",
                InputAction.FlightSupercruise => "X",
                InputAction.FlightCascade => "J",
                InputAction.FlightAutonav => "N",
                InputAction.FlightTargetNext => "T",
                InputAction.FlightTargetPrev => "Shift+T",
                InputAction.FlightLand => "F",
                InputAction.FlightDock => "G",
                InputAction.FlightContext => "F/G",
                InputAction.MapToggle => "Tab",
                InputAction.FlightMarket => "M",
                InputAction.FlightBoard => "L",
                InputAction.FlightRefuel => "R",
                InputAction.FlightComputer => "C",
                InputAction.FlightGuide => "H",
                InputAction.FlightChat => "Y",
                InputAction.MoveForward => "W",
                InputAction.MoveBack => "S",
                InputAction.MoveLeft => "A",
                InputAction.MoveRight => "D",
                InputAction.Jump => "Space",
                InputAction.Sprint => "Shift",
                InputAction.LookLeft or InputAction.LookRight or InputAction.LookUp or InputAction.LookDown => "Мышь",
                InputAction.MissionAbandon => "X",
                InputAction.MarketBuy => "B",
                InputAction.MarketSell => "N",
                InputAction.DialogueChoice1 or InputAction.ComputerLoad1 => "1",
                InputAction.DialogueChoice2 or InputAction.ComputerLoad2 => "2",
                InputAction.DialogueChoice3 or InputAction.ComputerLoad3 => "3",
                InputAction.DialogueChoice4 or InputAction.ComputerLoad4 => "4",
                InputAction.ComputerRun => "R",
                InputAction.ComputerStop => "S",
                InputAction.GuideBackToList => "←",
                InputAction.MapSetTarget => "T",
                _ => "?",
            };
        }

        if (device == InputDeviceKind.GamepadPlayStation)
        {
            if (asciiOnly)
            {
                return action switch
                {
                    InputAction.UiUp or InputAction.FlightTargetNext => "D↑",
                    InputAction.UiDown or InputAction.FlightTargetPrev => "D↓",
                    InputAction.UiLeft => "D←",
                    InputAction.UiRight or InputAction.MapToggle => "D→",
                    InputAction.UiPageUp or InputAction.FlightThrustBack => "L2",
                    InputAction.UiPageDown or InputAction.FlightThrustForward => "R2",
                    InputAction.UiTabPrev or InputAction.Sprint or InputAction.FlightRollLeft => "L1",
                    InputAction.UiTabNext or InputAction.FlightRollRight => "R1",
                    InputAction.UiConfirm or InputAction.UiRetryNextRun or InputAction.UiInteract
                        or InputAction.UiRecaptureMouse or InputAction.FlightContext or InputAction.FlightLand
                        or InputAction.FlightDock or InputAction.Jump or InputAction.MarketBuy
                        or InputAction.MapSetTarget or InputAction.ComputerLoad1 or InputAction.ComputerLoad2
                        or InputAction.ComputerLoad3 or InputAction.ComputerLoad4 or InputAction.DialogueChoice1
                        or InputAction.DialogueChoice2 or InputAction.DialogueChoice3 or InputAction.DialogueChoice4
                        or InputAction.GuideBackToList => "A",
                    InputAction.UiBack or InputAction.UiPause => "B",
                    InputAction.FlightSupercruise or InputAction.MissionAbandon or InputAction.MarketSell
                        or InputAction.ComputerRun => "X",
                    InputAction.FlightCascade or InputAction.GuideToggle or InputAction.ComputerStop => "Y",
                    InputAction.PaletteOpen or InputAction.FlightMarket or InputAction.FlightBoard
                        or InputAction.FlightRefuel or InputAction.FlightComputer or InputAction.FlightGuide => "Create",
                    InputAction.FlightAutonav => "D←",
                    InputAction.FlightPitchUp or InputAction.FlightPitchDown or InputAction.FlightYawLeft
                        or InputAction.FlightYawRight or InputAction.MoveForward or InputAction.MoveBack
                        or InputAction.MoveLeft or InputAction.MoveRight => "LS",
                    InputAction.FlightRollLeft or InputAction.FlightRollRight or InputAction.LookLeft
                        or InputAction.LookRight or InputAction.LookUp or InputAction.LookDown => "RS",
                    InputAction.FlightChat => "R3",
                    InputAction.EmoteWheel => "—",
                    InputAction.FlightPing => "Guide",
                    InputAction.FlightBoost => "—",
                    InputAction.PhotoMode => "—",
                    InputAction.QuickSave => "—",
                    InputAction.QuickLoad => "—",
                    InputAction.ShipInterior => "L3",
                    InputAction.Inventory => "—",
                    InputAction.QuestJournal => "—",
                    InputAction.SurfaceView => "R3",
                    InputAction.SurfaceSneak => "D↓",
                    InputAction.SurfaceHeadBob => "—",
                    InputAction.OnboardingHelp => "—",
                    InputAction.FlightView => "Create",
                    _ => "?",
                };
            }

            return action switch
            {
                InputAction.UiUp or InputAction.FlightTargetNext => "D↑",
                InputAction.UiDown or InputAction.FlightTargetPrev => "D↓",
                InputAction.UiLeft => "D←",
                InputAction.UiRight or InputAction.MapToggle => "D→",
                InputAction.UiPageUp or InputAction.FlightThrustBack => "L2",
                InputAction.UiPageDown or InputAction.FlightThrustForward => "R2",
                InputAction.UiTabPrev or InputAction.Sprint or InputAction.FlightRollLeft => "L1",
                InputAction.UiTabNext or InputAction.FlightRollRight => "R1",
                InputAction.UiConfirm or InputAction.UiRetryNextRun or InputAction.UiInteract
                    or InputAction.UiRecaptureMouse or InputAction.FlightContext or InputAction.FlightLand
                    or InputAction.FlightDock or InputAction.Jump or InputAction.MarketBuy
                    or InputAction.MapSetTarget or InputAction.ComputerLoad1 or InputAction.ComputerLoad2
                    or InputAction.ComputerLoad3 or InputAction.ComputerLoad4 or InputAction.DialogueChoice1
                    or InputAction.DialogueChoice2 or InputAction.DialogueChoice3 or InputAction.DialogueChoice4
                    or InputAction.GuideBackToList => "✕",
                InputAction.UiBack => "○",
                InputAction.UiPause => "Options",
                InputAction.FlightSupercruise or InputAction.MissionAbandon or InputAction.MarketSell
                    or InputAction.ComputerRun => "□",
                InputAction.FlightCascade or InputAction.GuideToggle or InputAction.ComputerStop => "△",
                InputAction.PaletteOpen or InputAction.FlightMarket or InputAction.FlightBoard
                    or InputAction.FlightRefuel or InputAction.FlightComputer or InputAction.FlightGuide => "Create",
                InputAction.FlightAutonav => "D←",
                InputAction.FlightPitchUp or InputAction.FlightPitchDown or InputAction.FlightYawLeft
                    or InputAction.FlightYawRight or InputAction.MoveForward or InputAction.MoveBack
                    or InputAction.MoveLeft or InputAction.MoveRight => "LS",
                InputAction.FlightRollLeft or InputAction.FlightRollRight or InputAction.LookLeft
                    or InputAction.LookRight or InputAction.LookUp or InputAction.LookDown => "RS",
                InputAction.FlightChat => "R3",
                InputAction.EmoteWheel => "—",
                InputAction.FlightPing => "Guide",
                InputAction.FlightBoost => "—",
                InputAction.PhotoMode => "—",
                InputAction.QuickSave => "—",
                InputAction.QuickLoad => "—",
                InputAction.ShipInterior => "L3",
                InputAction.Inventory => "—",
                InputAction.QuestJournal => "—",
                InputAction.SurfaceView => "R3",
                InputAction.SurfaceSneak => "D↓",
                InputAction.SurfaceHeadBob => "—",
                InputAction.OnboardingHelp => "—",
                InputAction.FlightView => "Share",
                _ => "?",
            };
        }

        // Xbox / Generic
        return action switch
        {
            InputAction.UiUp or InputAction.FlightTargetNext => "D↑",
            InputAction.UiDown or InputAction.FlightTargetPrev => "D↓",
            InputAction.UiLeft => "D←",
            InputAction.UiRight or InputAction.MapToggle => "D→",
            InputAction.UiPageUp or InputAction.FlightThrustBack => "LT",
            InputAction.UiPageDown or InputAction.FlightThrustForward => "RT",
            InputAction.UiTabPrev or InputAction.Sprint or InputAction.FlightRollLeft => "LB",
            InputAction.UiTabNext or InputAction.FlightRollRight => "RB",
            InputAction.UiConfirm or InputAction.UiRetryNextRun or InputAction.UiInteract
                or InputAction.UiRecaptureMouse or InputAction.FlightContext or InputAction.FlightLand
                or InputAction.FlightDock or InputAction.Jump or InputAction.MarketBuy
                or InputAction.MapSetTarget or InputAction.ComputerLoad1 or InputAction.ComputerLoad2
                or InputAction.ComputerLoad3 or InputAction.ComputerLoad4 or InputAction.DialogueChoice1
                or InputAction.DialogueChoice2 or InputAction.DialogueChoice3 or InputAction.DialogueChoice4
                or InputAction.GuideBackToList => "A",
            InputAction.UiBack => "B",
            InputAction.UiPause => "Start",
            InputAction.FlightSupercruise or InputAction.MissionAbandon or InputAction.MarketSell
                or InputAction.ComputerRun => "X",
            InputAction.FlightCascade or InputAction.GuideToggle or InputAction.ComputerStop => "Y",
            InputAction.PaletteOpen or InputAction.FlightMarket or InputAction.FlightBoard
                or InputAction.FlightRefuel or InputAction.FlightComputer or InputAction.FlightGuide => "View",
            InputAction.FlightAutonav => "D←",
            InputAction.FlightPitchUp or InputAction.FlightPitchDown or InputAction.FlightYawLeft
                or InputAction.FlightYawRight or InputAction.MoveForward or InputAction.MoveBack
                or InputAction.MoveLeft or InputAction.MoveRight => "LS",
            InputAction.FlightRollLeft or InputAction.FlightRollRight or InputAction.LookLeft
                or InputAction.LookRight or InputAction.LookUp or InputAction.LookDown => "RS",
            InputAction.FlightChat => "R3",
            InputAction.EmoteWheel => "—",
            InputAction.FlightPing => "Guide",
            InputAction.FlightBoost => "—",
            InputAction.PhotoMode => "—",
            InputAction.QuickSave => "—",
            InputAction.QuickLoad => "—",
            InputAction.ShipInterior => "L3",
            InputAction.Inventory => "—",
            InputAction.QuestJournal => "—",
            InputAction.SurfaceView => "R3",
            InputAction.SurfaceSneak => "D↓",
            InputAction.SurfaceHeadBob => "—",
            InputAction.OnboardingHelp => "—",
            InputAction.FlightView => "Share",
            _ => "?",
        };
    }

    /// <summary>Короткое русское название действия (для таблицы настроек/палитры/подсказок).</summary>
    public static string ActionName(InputAction action) => action switch
    {
        InputAction.UiUp => "вверх",
        InputAction.UiDown => "вниз",
        InputAction.UiLeft => "влево",
        InputAction.UiRight => "вправо",
        InputAction.UiPageUp => "страница вверх",
        InputAction.UiPageDown => "страница вниз",
        InputAction.UiTabPrev => "вкладка назад",
        InputAction.UiTabNext => "вкладка вперёд",
        InputAction.UiConfirm => "подтвердить",
        InputAction.UiBack => "назад",
        InputAction.UiPause => "меню/пауза",
        InputAction.UiInteract => "взаимодействовать",
        InputAction.UiRetryNextRun => "ещё рейс",
        InputAction.UiRecaptureMouse => "вернуть мышь",
        InputAction.PaletteOpen => "команды",
        InputAction.GuideToggle => "путеводитель",
        InputAction.EmoteWheel => "колесо эмоций",
        InputAction.FlightPing => "пинг-маяк",
        InputAction.PhotoMode => "фоторежим",
        InputAction.QuickSave => "быстрое сохранение",
        InputAction.QuickLoad => "быстрая загрузка",
        InputAction.ShipInterior => "прогулка по кораблю",
        InputAction.Inventory => "рюкзак",
        InputAction.Diary => "дневник",
        InputAction.QuestJournal => "журнал заданий",
        InputAction.FlightPitchUp => "тангаж вверх",
        InputAction.FlightPitchDown => "тангаж вниз",
        InputAction.FlightYawLeft => "рыскание влево",
        InputAction.FlightYawRight => "рыскание вправо",
        InputAction.FlightRollLeft => "крен влево",
        InputAction.FlightRollRight => "крен вправо",
        InputAction.FlightStrafeLeft => "тяга влево",
        InputAction.FlightStrafeRight => "тяга вправо",
        InputAction.FlightLiftUp => "тяга вверх",
        InputAction.FlightLiftDown => "тяга вниз",
        InputAction.FlightThrustForward => "тяга вперёд",
        InputAction.FlightThrustBack => "торможение",
        InputAction.FlightBoost => "ускорение (резерв)",
        InputAction.FlightSupercruise => "суперкруиз",
        InputAction.FlightCascade => "«Каскадёр»",
        InputAction.FlightAutonav => "автонавигация",
        InputAction.FlightTargetNext => "следующая цель",
        InputAction.FlightTargetPrev => "предыдущая цель",
        InputAction.FlightLand => "посадка/взлёт",
        InputAction.FlightDock => "стыковка",
        InputAction.FlightContext => "посадка/стыковка (контекст)",
        InputAction.MapToggle => "карта системы",
        InputAction.FlightMarket => "рынок",
        InputAction.FlightBoard => "доска контрактов",
        InputAction.FlightRefuel => "заправка",
        InputAction.FlightComputer => "бортовой ПК",
        InputAction.FlightGuide => "путеводитель",
        InputAction.MoveForward => "идти вперёд",
        InputAction.MoveBack => "идти назад",
        InputAction.MoveLeft => "шаг влево",
        InputAction.MoveRight => "шаг вправо",
        InputAction.Jump => "прыжок",
        InputAction.Sprint => "бег",
        InputAction.LookLeft => "обзор влево",
        InputAction.LookRight => "обзор вправо",
        InputAction.LookUp => "обзор вверх",
        InputAction.LookDown => "обзор вниз",
        InputAction.MissionAbandon => "расторгнуть контракт",
        InputAction.MarketBuy => "купить 1",
        InputAction.MarketSell => "продать 1",
        InputAction.DialogueChoice1 => "выбор 1",
        InputAction.DialogueChoice2 => "выбор 2",
        InputAction.DialogueChoice3 => "выбор 3",
        InputAction.DialogueChoice4 => "выбор 4",
        InputAction.ComputerLoad1 => "прошивка 1",
        InputAction.ComputerLoad2 => "прошивка 2",
        InputAction.ComputerLoad3 => "прошивка 3",
        InputAction.ComputerLoad4 => "прошивка 4",
        InputAction.ComputerRun => "пуск",
        InputAction.ComputerStop => "стоп",
        InputAction.GuideBackToList => "назад к списку",
        InputAction.MapSetTarget => "назначить цель",
        InputAction.FlightChat => "чат",
        InputAction.SurfaceView => "вид (1-е/3-е лицо)",
        InputAction.SurfaceSneak => "красться",
        InputAction.SurfaceHeadBob => "покачивание камеры",
        InputAction.OnboardingHelp => "подсказка «что дальше»",
        InputAction.FlightView => "вид корабля (кабина/снаружи)",
        _ => action.ToString(),
    };

    /// <summary>Подставляет в шаблон глифы действий вместо токенов <c>{name}</c>.</summary>
    public static string Format(string template, InputDeviceKind device, bool asciiOnly = false)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        string result = template;
        if (IsGamepad(device))
        {
            string padNav = device == InputDeviceKind.GamepadPlayStation
                ? "D-pad"
                : asciiOnly ? "[D-pad]" : "(D-pad)";
            result = result.Replace("{pad_v}", padNav, StringComparison.Ordinal)
                .Replace("{pad_h}", padNav, StringComparison.Ordinal);
        }

        foreach (KeyValuePair<string, InputAction> token in Tokens)
        {
            string placeholder = "{" + token.Key + "}";
            if (result.Contains(placeholder, StringComparison.Ordinal))
            {
                result = result.Replace(placeholder, Prompt(token.Value, device, asciiOnly), StringComparison.Ordinal);
            }
        }

        return result;
    }

    /// <summary>Подсказка главного меню.</summary>
    public static string MainMenuHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return Format("{up}{down} выбор · {confirm} — подтвердить · {guide} — путеводитель", device, asciiOnly);
        }

        return Format("{pad_v} выбор · {confirm} — выбрать · {guide} — путеводитель", device, asciiOnly);
    }

    /// <summary>
    /// Фрагмент подсказки «дневник пилота» для строк помощи (« · [U] — дневник»). На геймпаде
    /// отдельной кнопки нет — дневник открывается через паузу, поэтому фрагмент пустой, чтобы
    /// подсказка не обещала несуществующую кнопку.
    /// </summary>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">Использовать ASCII-глифы для PlayStation.</param>
    public static string DiaryHint(InputDeviceKind device, bool asciiOnly = false) =>
        IsGamepad(device) ? string.Empty : " · " + Prompt(InputAction.Diary, device, asciiOnly) + " — дневник";

    /// <summary>Длинная строка помощи полёта (под HUD): 2–3 короткие строки вместо одной простыни.</summary>
    /// <remarks>
    /// На 640×480 одна длинная строка нечитаема: мелкий текст тонет в звёздной пыли. Поэтому
    /// помощь разбита на три смысловые строки (полёт/оружие навигации · цель и посадка · экраны),
    /// а полный список клавиш живёт в путеводителе. Все ключевые глаголы остаются на месте,
    /// включая «Esc/Start — пауза». Клавиша дневника живёт в компактной строке HUD
    /// (<see cref="FlightHelpCompact"/>) и в строке-подсказке «куда унесли подробности»:
    /// длинная помощь уже у предела читаемой длины.
    /// </remarks>
    public static string FlightHelp(InputDeviceKind device, bool asciiOnly = false, FlightMode mode = FlightMode.EliteAligned)
    {
        if (mode == FlightMode.Newtonian)
        {
            return Format(IsGamepad(device)
                ? "{pitch_up} штурвал · {roll_left}/{roll_right} крен · {strafe_right} смещение · {thrust_forward}/{thrust_back} тяга\n"
                    + "{target_next} цель · {context} посадка/док · {map} карта · {pause} пауза\n"
                    + "{palette} доска/рынок/заправка/ПК/гид · {chat} чат"
                : "{pitch_up}{pitch_down}{roll_left}{roll_right}{yaw_left}{yaw_right} полёт · [←↑↓→] смещение · {thrust_forward}{thrust_back} тяга\n"
                    + "{target_next} цель · {land}/{dock} посадка · {interact} станция · {map} карта · {computer} ПК · {pause} пауза\n"
                    + "{board} доска · {market} рынок · {refuel} заправка · {chat} чат · {guide} гид",
                device, asciiOnly);
        }

        if (!IsGamepad(device))
        {
            return Format(
                "{pitch_up}{pitch_down}{roll_left}{roll_right}{yaw_left}{yaw_right} полёт · {thrust_forward}{thrust_back} тяга · {supercruise} круиз · {cascade} Каскадёр\n"
                + "{target_next} цель · {land}/{dock} посадка · {interact} станция · {map} карта · {computer} ПК · {pause} пауза\n"
                + "{autonav} авто · {board} доска · {market} рынок · {refuel} заправка · {chat} чат · {guide} гид",
                device,
                asciiOnly);
        }

        return Format(
            "{pitch_up} штурвал · {thrust_forward}/{thrust_back} тяга · {supercruise} круиз · {cascade} Каскадёр\n"
            + "{target_next} цель · {land} посадка · {interact} станция · {map} карта · {computer} ПК · {pause} пауза\n"
            + "{autonav} авто · {palette} доска/рынок/заправка/ПК/гид · {chat} чат",
            device,
            asciiOnly);
    }

    /// <summary>
    /// Короткая контекстная подсказка полёта для HUD (1–2 строки): только главные органы
    /// управления и ключ путеводителя, где лежит полный список клавиш. В Frontier6DOF
    /// обязательно упоминает смещение (боковую/вертикальную тягу).
    /// </summary>
    public static string FlightHelpCompact(InputDeviceKind device, bool asciiOnly = false, FlightMode mode = FlightMode.EliteAligned)
    {
        if (mode == FlightMode.Newtonian)
        {
            return Format(IsGamepad(device)
                ? "{pitch_up} штурвал · {roll_left}/{roll_right} крен · {strafe_right} смещение\n"
                    + "{thrust_forward}/{thrust_back} тяга/тормоз · {target_next} цель · {land}/{dock} · {chat} чат · {guide} все клавиши"
                : "{pitch_up}{pitch_down}{roll_left}{roll_right}{yaw_left}{yaw_right} полёт · [←↑↓→] смещение · {thrust_forward}/{thrust_back} тяга/тормоз\n"
                    + "{target_next} цель · {land}/{dock} · {photo} фото · {chat} чат · {guide} все клавиши",
                device, asciiOnly) + DiaryHint(device, asciiOnly);
        }

        return Format(IsGamepad(device)
            ? "{pitch_up} штурвал · {thrust_forward}/{thrust_back} тяга · {supercruise} круиз · {cascade} Каскадёр\n"
                + "{target_next} цель · {autonav} авто · {land}/{dock} · {interior} внутрь · {chat} чат · {guide} все клавиши"
            : "{pitch_up}{pitch_down}{roll_left}{roll_right}{yaw_left}{yaw_right} полёт · {thrust_forward}{thrust_back} тяга · {supercruise} круиз · {cascade} Каскадёр\n"
                + "{target_next} цель · {autonav} авто · {land}/{dock} посадка/стыковка · {photo} фото · {interior} внутрь · {chat} чат · {guide} все клавиши",
            device,
            asciiOnly) + DiaryHint(device, asciiOnly);
    }

    /// <summary>
    /// Короткая подсказка управления текстовым чатом (показывается в шапке панели чата):
    /// отправка, закрытие, канал, история ввода, прокрутка истории и быстрые фразы.
    /// </summary>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">Использовать ASCII-глифы для PlayStation.</param>
    public static string ChatHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "Tab канал · ↑↓ история · PgUp/PgDn листать · Enter отпр. · Esc";
        }

        return Format(
            "{tab_prev}/{tab_next} канал · {pad_v} фразы · {supercruise} фраза · {confirm} отпр. · {back}",
            device,
            asciiOnly);
    }

    /// <summary>Подсказка управления быстрыми фразами чата на тач-экране/мышью.</summary>
    public static string ChatTouchHint() => "Коснитесь канала/фразы; поле ввода откроет экранную клавиатуру.";

    /// <summary>
    /// Подсказка фоторежима полёта (две строки): обзор, зум/FOV, фильтр, точка съёмки,
    /// скриншот и скрытие панели. Строится под текущее устройство ввода.
    /// </summary>
    public static string PhotoModeHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return Format(
                "WASD/стрелки/мышь — обзор · колесо/Q/E — зум · V — вид · F/Tab — фильтр\n"
                + "{confirm}/ЛКМ/Пробел — скриншот · G — сетка · H — панель · {back}/{photo} — выход",
                device,
                asciiOnly);
        }

        return Format(
            "{pad_v} — обзор · {page_down}/{page_up} — зум · {supercruise} — вид · {tab_next}/{tab_prev} — фильтр\n"
            + "{confirm} — скриншот · {cascade} — панель · {back} — выход",
            device,
            asciiOnly);
    }

    /// <summary>Короткая строка помощи полёта (если showHints выключен — пусто).</summary>
    public static string FlightHintShort(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return Format("{supercruise} суперкруиз · {cascade} Каскадёр · {autonav} авто · {map} карта · {palette} команды", device, asciiOnly);
        }

        return Format("{supercruise} суперкруиз · {cascade} Каскадёр · {autonav} авто · {map} карта · {palette} команды", device, asciiOnly);
    }

    /// <summary>Подсказка свободной прогулки по станции.</summary>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">Использовать ASCII-глифы для PlayStation.</param>
    /// <param name="firstPerson">Включён ли вид от первого лица (Z / R3 в хабе).</param>
    public static string StationHint(InputDeviceKind device, bool asciiOnly = false, bool firstPerson = false)
    {
        // Короткая строка для HUD: только главные клавиши; полный список — в путеводителе (H/F1)
        // и в краткой помощи по F2 (там же эмоции V и профиль помощи).
        string view = firstPerson ? "1-е" : "3-е";
        if (!IsGamepad(device))
        {
                return "WASD — идти · [Shift] — бег · [E] — действие · [Y] — чат · вид " + view
                + " [Z] · [M] — карта · [U] — дневник · [J] — ранги · [F2] — что дальше?"
                + " · [H] — путеводитель · [F10] — фото";
        }

        return Format(
            "{move_forward} идти · {interact} действие · {chat} чат · {view} вид: " + view
            + " лицо · {map} карта станции · {guide} путеводитель · {pause} пауза",
            device,
            asciiOnly);
    }

    /// <summary>Подсказка прогулки внутри корабля (HUD интерьера).</summary>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">Использовать ASCII-глифы для PlayStation.</param>
    /// <param name="firstPerson">Включён ли вид от первого лица (Z / R3 в интерьере).</param>
    public static string ShipInteriorHint(InputDeviceKind device, bool asciiOnly = false, bool firstPerson = false)
    {
        string view = firstPerson ? "1-е" : "3-е";
        if (!IsGamepad(device))
        {
            return "WASD — идти · [Shift] — бег · [Space] — прыжок · [E] — действие · вид " + view
                + " [Z] · [U] — дневник · [Esc] — пауза · [K] — в кокпит · [F10] — фото";
        }

        return Format(
            "{move_forward} идти · {interact} действие · {sprint} бег · {view} вид: " + view
            + " лицо · {pause} пауза · {interior} в кокпит",
            device,
            asciiOnly);
    }

    /// <summary>Подсказка информационной панели интерьера (терминал/пульт/койка/ящик).</summary>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">Использовать ASCII-глифы для PlayStation.</param>
    public static string ShipInteriorPanelHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "W/S или [↑]/[↓] — прокрутка · [Esc]/ЛКМ — закрыть";
        }

        return Format("{pad_v} — прокрутка · {interact}/{back} — закрыть", device, asciiOnly);
    }

    /// <summary>Подсказка сцены старта корабля на станции.</summary>
    public static string StationLaunchHint(InputDeviceKind device, bool asciiOnly = false) =>
        IsGamepad(device)
            ? Format("{confirm} / {back} — пропустить", device, asciiOnly)
            : "[Enter] / [Esc] — пропустить";

    /// <summary>Подсказка 3D-интро.</summary>
    public static string IntroHint(InputDeviceKind device, bool airlock, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return airlock ? "[Esc] — пропустить" : "[Enter / D / клик] — к шлюзу · [Esc] — пропустить";
        }

        return airlock
            ? Format("{back} — пропустить", device, asciiOnly)
            : Format("{confirm} — к шлюзу · {back} — пропустить", device, asciiOnly);
    }

    /// <summary>Подсказка доски контрактов (полёт и хаб).</summary>
    public static string MissionBoardHint(InputDeviceKind device, bool hasActive, bool hasOffers, bool asciiOnly = false)
    {
        if (!hasOffers)
        {
            return IsGamepad(device)
                ? Format("Доска пуста · {back} — закрыть", device, asciiOnly)
                : "Доска пуста · [Esc]/[L] — закрыть";
        }

        if (!IsGamepad(device))
        {
            return hasActive
                ? "W/S или [↑]/[↓] — выбор · [Enter] — принять · удерживайте [X] — расторгнуть · [Esc]/[L] — закрыть"
                : "W/S или [↑]/[↓] — выбор · [Enter] — принять · [Esc]/[L] — закрыть";
        }

        return hasActive
            ? Format("{pad_v} — выбор · {confirm} — принять · удерживайте {abandon} — расторгнуть · {back} — закрыть", device, asciiOnly)
            : Format("{pad_v} — выбор · {confirm} — принять · {back} — закрыть", device, asciiOnly);
    }

    /// <summary>Подсказка рынка.</summary>
    public static string MarketHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "W/S или [↑]/[↓] — выбор · [B] — купить 1 · [N] — продать 1 · [M]/[Esc] — выйти";
        }

        return Format("{pad_v} — выбор · {confirm} — купить 1 · {sell} — продать 1 · {back} — выйти", device, asciiOnly);
    }

    /// <summary>Подсказка карты системы.</summary>
    public static string MapHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return Format(
                "{map_nav}/W S — выбор · {confirm}/{map_target} — цель · {map}/{back} — закрыть · Shift+Tab — мироздание",
                device,
                asciiOnly);
        }

        return Format("{pad_v} — выбор · {confirm} — назначить цель · {back} — закрыть", device, asciiOnly);
    }

    /// <summary>Подсказка бортового ПК.</summary>
    public static string ComputerHint(InputDeviceKind device, int selectedProgram, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "[1]-[4] — прошивка · [R] — пуск · [S] — стоп · [U] — дневник · [C]/[Esc] — выход";
        }

        return Format(
            "{tab_prev}/{tab_next} — прошивка (" + (selectedProgram + 1) + ") · {confirm} — загрузить · {run} — пуск · {stop} — стоп · {back} — выход",
            device,
            asciiOnly);
    }

    /// <summary>Подсказка путеводителя (список).</summary>
    public static string GuideListHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "[↑]/[↓] выбор · [←]/[→]/[Tab] раздел/статья · [Enter] читать · [H]/[Esc] выход";
        }

        return Format("{pad_v} — выбор · {tab_prev}/{tab_next} — колонка · {confirm} — читать · {back} — выход", device, asciiOnly);
    }

    /// <summary>Подсказка путеводителя (статья).</summary>
    public static string GuideArticleHint(InputDeviceKind device, bool teaser, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return teaser
                ? "[↑]/[↓] прокрутка · [←] назад · [Enter] — предзаказ · [H]/[Esc] выход"
                : "[↑]/[↓] прокрутка · [←] назад · [H]/[Esc] выход";
        }

        return teaser
            ? Format("{pad_v} — прокрутка · {back_to_list} — к списку · {confirm} — предзаказ · {palette} — выход", device, asciiOnly)
            : Format("{pad_v} — прокрутка · {back_to_list} — к списку · {palette} — выход", device, asciiOnly);
    }

    /// <summary>Подсказка диалога с NPC.</summary>
    public static string DialogueHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "W/S или [↑]/[↓] — выбор · [Enter]/[Space]/[E] — далее · [1]-[4] — пункт · [Esc] — закрыть";
        }

        return Format("{pad_v} — выбор · {confirm} — далее · {back} — закрыть", device, asciiOnly);
    }

    /// <summary>Подсказка доски контрактов в хабе.</summary>
    public static string HubBoardHint(InputDeviceKind device, bool hasOffers, bool hasActive, bool asciiOnly = false) =>
        MissionBoardHint(device, hasActive, hasOffers, asciiOnly);

    /// <summary>Подпись кнопки «Ещё рейс» на «Полётном листе».</summary>
    public static string SummaryNextLabel(InputDeviceKind device, bool asciiOnly = false) =>
        Prompt(InputAction.UiRetryNextRun, device, asciiOnly) + (IsGamepad(device) ? " — ещё рейс" : " — ещё рейс");

    /// <summary>Подпись кнопки выхода в меню на «Полётном листе».</summary>
    public static string SummaryExitLabel(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "[Esc] — в меню";
        }

        return Prompt(InputAction.UiPause, device, asciiOnly) + " удерживайте — в меню";
    }

    /// <summary>Подсказка палитры команд.</summary>
    public static string PaletteHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "[W]/[S] или [↑]/[↓] — выбор · [Enter] — выполнить · [Esc] — закрыть";
        }

        return Format("{pad_v} — выбор · {confirm} — выполнить · {back} — закрыть", device, asciiOnly);
    }

    /// <summary>Подсказка вкладки настроек.</summary>
    public static string SettingsFooterHint(InputDeviceKind device, bool asciiOnly = false)
    {
        if (!IsGamepad(device))
        {
            return "[Tab]/[Shift+Tab] — вкладка · [↑]/[↓] — выбор · [←]/[→] — значение · [Enter] — переключить · [Esc] — закрыть";
        }

        return Format("{tab_prev}/{tab_next} — вкладка · {pad_v} — выбор · {pad_h} — значение · {confirm} — переключить · {back} — закрыть", device, asciiOnly);
    }

    /// <summary>Текст удержания для расторжения контракта.</summary>
    public static string HoldAbandonLabel(InputDeviceKind device, bool asciiOnly = false) =>
        "Удерживайте " + Prompt(InputAction.MissionAbandon, device, asciiOnly) + " — расторгнуть";

    /// <summary>Текст удержания для выхода в меню.</summary>
    public static string HoldExitLabel(InputDeviceKind device, bool asciiOnly = false) =>
        "Удерживайте " + Prompt(InputAction.UiPause, device, asciiOnly) + " — выход в меню";

    private static Dictionary<string, InputAction> BuildTokens()
    {
        var map = new Dictionary<string, InputAction>(StringComparer.OrdinalIgnoreCase)
        {
            ["up"] = InputAction.UiUp,
            ["down"] = InputAction.UiDown,
            ["left"] = InputAction.UiLeft,
            ["right"] = InputAction.UiRight,
            ["page_up"] = InputAction.UiPageUp,
            ["page_down"] = InputAction.UiPageDown,
            ["tab_prev"] = InputAction.UiTabPrev,
            ["tab_next"] = InputAction.UiTabNext,
            ["confirm"] = InputAction.UiConfirm,
            ["back"] = InputAction.UiBack,
            ["pause"] = InputAction.UiPause,
            ["interact"] = InputAction.UiInteract,
            ["retry"] = InputAction.UiRetryNextRun,
            ["palette"] = InputAction.PaletteOpen,
            ["guide"] = InputAction.GuideToggle,
            ["emote"] = InputAction.EmoteWheel,
            ["ping"] = InputAction.FlightPing,
            ["photo"] = InputAction.PhotoMode,
            ["save"] = InputAction.QuickSave,
            ["load"] = InputAction.QuickLoad,
            ["interior"] = InputAction.ShipInterior,
            ["view"] = InputAction.SurfaceView,
            ["sneak"] = InputAction.SurfaceSneak,
            ["headbob"] = InputAction.SurfaceHeadBob,
            ["diary"] = InputAction.Diary,
            ["onboarding"] = InputAction.OnboardingHelp,
            ["ship_view"] = InputAction.FlightView,
            ["pitch_up"] = InputAction.FlightPitchUp,
            ["pitch_down"] = InputAction.FlightPitchDown,
            ["yaw_left"] = InputAction.FlightYawLeft,
            ["yaw_right"] = InputAction.FlightYawRight,
            ["roll_left"] = InputAction.FlightRollLeft,
            ["roll_right"] = InputAction.FlightRollRight,
            ["strafe_right"] = InputAction.FlightStrafeRight,
            ["thrust_forward"] = InputAction.FlightThrustForward,
            ["thrust_back"] = InputAction.FlightThrustBack,
            ["supercruise"] = InputAction.FlightSupercruise,
            ["cascade"] = InputAction.FlightCascade,
            ["autonav"] = InputAction.FlightAutonav,
            ["target_next"] = InputAction.FlightTargetNext,
            ["target_prev"] = InputAction.FlightTargetPrev,
            ["land"] = InputAction.FlightLand,
            ["dock"] = InputAction.FlightDock,
            ["context"] = InputAction.FlightContext,
            ["map_toggle"] = InputAction.MapToggle,
            ["map"] = InputAction.MapToggle,
            ["market"] = InputAction.FlightMarket,
            ["board"] = InputAction.FlightBoard,
            ["refuel"] = InputAction.FlightRefuel,
            ["computer"] = InputAction.FlightComputer,
            ["chat"] = InputAction.FlightChat,
            ["move_forward"] = InputAction.MoveForward,
            ["move_back"] = InputAction.MoveBack,
            ["move_left"] = InputAction.MoveLeft,
            ["move_right"] = InputAction.MoveRight,
            ["sprint"] = InputAction.Sprint,
            ["jump"] = InputAction.Jump,
            ["ls"] = InputAction.MoveForward,
            ["look_right"] = InputAction.LookRight,
            ["abandon"] = InputAction.MissionAbandon,
            ["buy"] = InputAction.MarketBuy,
            ["sell"] = InputAction.MarketSell,
            ["run"] = InputAction.ComputerRun,
            ["stop"] = InputAction.ComputerStop,
            ["back_to_list"] = InputAction.GuideBackToList,
            ["map_target"] = InputAction.MapSetTarget,
            ["map_nav"] = InputAction.UiUp,
            ["pad_v"] = InputAction.UiUp,
            ["pad_h"] = InputAction.UiLeft,
        };
        return map;
    }
}
