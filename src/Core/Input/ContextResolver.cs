using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Input;

/// <summary>
/// Чистый стек контекстов ввода: push/pop/replace, вершина, режим мыши и матрица допустимых
/// действий. Godot-адаптер (<c>Controls</c>) лишь применяет результат к <c>Input.MouseMode</c>.
/// </summary>
public sealed class ContextResolver
{
    private readonly List<InputContext> _stack = new();

    /// <summary>Текущая вершина стека (или <see cref="InputContext.Menu"/> при пустом стеке).</summary>
    public InputContext Top => _stack.Count > 0 ? _stack[^1] : InputContext.Menu;

    /// <summary>Глубина стека.</summary>
    public int Count => _stack.Count;

    /// <summary>Была ли смена вершины/стека последним действием.</summary>
    public bool Push(InputContext context)
    {
        if (_stack.Count > 0 && _stack[^1] == context)
        {
            return false;
        }

        _stack.Add(context);
        return true;
    }

    /// <summary>Снимает вершину, только если она совпадает с <paramref name="context"/>.</summary>
    public bool Pop(InputContext context)
    {
        if (_stack.Count == 0 || _stack[^1] != context)
        {
            return false;
        }

        _stack.RemoveAt(_stack.Count - 1);
        return true;
    }

    /// <summary>Заменяет вершину стека (или кладёт первый элемент).</summary>
    public bool Replace(InputContext context)
    {
        if (_stack.Count == 0)
        {
            _stack.Add(context);
            return true;
        }

        if (_stack[^1] == context)
        {
            return false;
        }

        _stack[^1] = context;
        return true;
    }

    /// <summary>Полностью сбрасывает стек в указанный контекст.</summary>
    public void Reset(InputContext context)
    {
        _stack.Clear();
        _stack.Add(context);
    }

    /// <summary>Есть ли контекст где-либо в стеке.</summary>
    public bool Contains(InputContext context) => _stack.Contains(context);

    /// <summary>Снимает контексты до указанного включительно (если он есть в стеке).</summary>
    public bool PopTo(InputContext context)
    {
        int index = _stack.LastIndexOf(context);
        if (index < 0)
        {
            return false;
        }

        _stack.RemoveRange(index, _stack.Count - index);
        return true;
    }

    /// <summary>Копия стека снизу вверх (для отладки/тестов).</summary>
    public InputContext[] Snapshot() => _stack.ToArray();

    /// <summary>Режим указателя для контекста.</summary>
    public static PointerMode MouseModeFor(InputContext context) => context.PointerModeFor();

    /// <summary>Допустимо ли действие в указанном контексте.</summary>
    public static bool IsActionAllowed(InputContext context, InputAction action)
    {
        if (context == InputContext.Transition)
        {
            return false;
        }

        if (InputContextRules.IsModal(context))
        {
            return IsModalActionAllowed(context, action);
        }

        switch (context)
        {
            case InputContext.Menu:
                return IsUiNavigation(action)
                    || action is InputAction.UiConfirm or InputAction.UiBack or InputAction.GuideToggle
                        or InputAction.OnboardingHelp;

            case InputContext.Intro:
                return action is InputAction.UiConfirm or InputAction.UiBack or InputAction.UiPause;

            case InputContext.StationRoam:
                return IsStationAction(action) || IsUiNavigation(action)
                    || action is InputAction.UiInteract or InputAction.UiBack or InputAction.UiPause
                        or InputAction.GuideToggle or InputAction.PaletteOpen or InputAction.UiRecaptureMouse
                        or InputAction.EmoteWheel or InputAction.OnboardingHelp or InputAction.MapToggle
                        or InputAction.SurfaceView or InputAction.PhotoMode or InputAction.QuestJournal
                        or InputAction.Diary;

            case InputContext.StationLaunch:
                return action is InputAction.UiConfirm or InputAction.UiBack or InputAction.UiPause;

            case InputContext.Flight:
                return IsFlightAction(action) || IsUiNavigation(action)
                    || action is InputAction.UiPause or InputAction.UiBack or InputAction.PaletteOpen
                        or InputAction.UiRecaptureMouse or InputAction.GuideToggle or InputAction.EmoteWheel
                        or InputAction.FlightPing or InputAction.PhotoMode or InputAction.ShipInterior
                        or InputAction.Inventory or InputAction.QuestJournal or InputAction.Diary
                        or InputAction.QuickSave or InputAction.QuickLoad or InputAction.OnboardingHelp
                        or InputAction.FlightView;

            case InputContext.ShipInterior:
                return IsStationAction(action) || IsUiNavigation(action)
                    || action is InputAction.UiInteract or InputAction.UiBack or InputAction.UiPause
                        or InputAction.UiRecaptureMouse or InputAction.ShipInterior or InputAction.OnboardingHelp
                        or InputAction.SurfaceView or InputAction.PhotoMode or InputAction.Diary;

            case InputContext.FlightLanding:
                return action is InputAction.UiPause or InputAction.UiBack or InputAction.PaletteOpen
                    or InputAction.FlightLand or InputAction.FlightMarket or InputAction.FlightComputer
                    or InputAction.FlightGuide or InputAction.UiConfirm or InputAction.UiRecaptureMouse
                    or InputAction.OnboardingHelp or InputAction.Diary;

            default:
                return false;
        }
    }

    private static bool IsModalActionAllowed(InputContext context, InputAction action)
    {
        if (context == InputContext.GuideModal)
        {
            return IsUiNavigation(action)
                || action is InputAction.UiConfirm or InputAction.UiBack or InputAction.UiPause
                    or InputAction.GuideBackToList or InputAction.GuideToggle or InputAction.FlightGuide
                    or InputAction.PaletteOpen or InputAction.UiInteract;
        }

        if (context == InputContext.Summary)
        {
            return action is InputAction.UiRetryNextRun or InputAction.UiConfirm or InputAction.UiBack
                or InputAction.UiPause or InputAction.UiLeft or InputAction.UiRight;
        }

        if (context == InputContext.Palette)
        {
            return action is InputAction.UiUp or InputAction.UiDown or InputAction.UiLeft or InputAction.UiRight
                or InputAction.UiConfirm or InputAction.UiBack or InputAction.UiPause or InputAction.PaletteOpen;
        }

        if (context == InputContext.PhotoMode)
        {
            return action is InputAction.PhotoMode or InputAction.UiPause or InputAction.UiBack
                or InputAction.UiConfirm;
        }

        // Общие модальные панели (пауза, меню, диалоги станции/полёта): дневник пилота входит
        // в набор, потому что пункт «Дневник пилота» открывает тот же оверлей; панель дневника
        // после открытия сама перехватывает ввод, поэтому остальные игровые действия здесь
        // по-прежнему заблокированы.
        return IsUiNavigation(action) || action is InputAction.UiConfirm or InputAction.UiBack or InputAction.UiPause
            or InputAction.UiInteract or InputAction.QuestJournal or InputAction.Diary
            or InputAction.MissionAbandon or InputAction.MarketBuy or InputAction.MarketSell
            or InputAction.DialogueChoice1 or InputAction.DialogueChoice2 or InputAction.DialogueChoice3
            or InputAction.DialogueChoice4 or InputAction.ComputerLoad1 or InputAction.ComputerLoad2
            or InputAction.ComputerLoad3 or InputAction.ComputerLoad4 or InputAction.ComputerRun
            or InputAction.ComputerStop or InputAction.MapSetTarget or InputAction.FlightMarket
            or InputAction.FlightBoard or InputAction.FlightComputer or InputAction.FlightGuide
or InputAction.GuideToggle or InputAction.PaletteOpen or InputAction.MapToggle;
    }

    private static bool IsUiNavigation(InputAction action) => action is InputAction.UiUp or InputAction.UiDown
        or InputAction.UiLeft or InputAction.UiRight or InputAction.UiPageUp or InputAction.UiPageDown
        or InputAction.UiTabPrev or InputAction.UiTabNext;

    private static bool IsStationAction(InputAction action) => action is InputAction.MoveForward or InputAction.MoveBack
        or InputAction.MoveLeft or InputAction.MoveRight or InputAction.Jump or InputAction.Sprint
        or InputAction.LookLeft or InputAction.LookRight or InputAction.LookUp or InputAction.LookDown;

    private static bool IsFlightAction(InputAction action) => action is InputAction.FlightPitchUp
        or InputAction.FlightPitchDown or InputAction.FlightYawLeft or InputAction.FlightYawRight
        or InputAction.FlightRollLeft or InputAction.FlightRollRight or InputAction.FlightThrustForward
        or InputAction.FlightStrafeLeft or InputAction.FlightStrafeRight or InputAction.FlightLiftUp or InputAction.FlightLiftDown
        or InputAction.FlightThrustBack or InputAction.FlightBoost or InputAction.FlightSupercruise
        or InputAction.FlightCascade or InputAction.FlightAutonav or InputAction.FlightTargetNext
        or InputAction.FlightTargetPrev or InputAction.FlightLand or InputAction.FlightDock
        or InputAction.FlightContext or InputAction.MapToggle or InputAction.FlightMarket
        or InputAction.FlightBoard or InputAction.FlightRefuel or InputAction.FlightComputer
        or InputAction.FlightGuide or InputAction.FlightChat or InputAction.UiInteract;
}
