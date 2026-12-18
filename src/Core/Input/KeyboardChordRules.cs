using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Input;

/// <summary>
/// Клавиатурные аккорды «Shift + клавиша»: какие действия обязаны уступать аккорду.
/// </summary>
/// <remarks>
/// <para>
/// Godot сопоставляет нажатие с лишним модификатором и с привязкой без модификатора, а обратное
/// неверно: привязка «Shift+Tab» не срабатывает от обычного Tab, но обычная «Tab» срабатывает от
/// Shift+Tab (проверено <c>InputMap.EventIsAction</c> на 4.7.1: <c>shift+Tab → ui_tab_next = true</c>).
/// Поэтому <c>Shift+Tab</c> одновременно включает и <see cref="InputAction.UiTabPrev"/>, и всё, что
/// висит на обычном Tab.
/// </para>
/// <para>
/// Набор вычисляется из <see cref="BindingTable"/>: любое действие с «обычной» клавиатурной
/// привязкой на клавише, у которой у другого действия есть Shift-привязка, попадает в теневой
/// набор. Новая Shift-привязка автоматически добавляет свои жертвы — список не нужно править руками.
/// </para>
/// <para>
/// Детерминировано: только перечисление действий и таблица привязок, без времени и случайности.
/// </para>
/// </remarks>
public static class KeyboardChordRules
{
    private static readonly InputAction[] ShadowedActions = BuildShadowedByShift();

    /// <summary>Действия, которые не срабатывают, пока удерживается Shift (в порядке объявления).</summary>
    public static IReadOnlyList<InputAction> ShadowedByShift => ShadowedActions;

    /// <summary>Уступает ли действие Shift-аккорду на своей физической клавише.</summary>
    /// <param name="action">Проверяемое действие.</param>
    /// <returns><see langword="true"/>, если нажатие с зажатым Shift не должно включать действие.</returns>
    public static bool IsShadowedByShift(InputAction action)
    {
        for (int i = 0; i < ShadowedActions.Length; i++)
        {
            if (ShadowedActions[i] == action)
            {
                return true;
            }
        }

        return false;
    }

    private static InputAction[] BuildShadowedByShift()
    {
        var shiftedCodes = new HashSet<int>();
        InputAction[] actions = Enum.GetValues<InputAction>();
        foreach (InputAction action in actions)
        {
            foreach (Binding binding in BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, action))
            {
                if (binding.Device == BindingDevice.Keyboard && binding.Shift)
                {
                    shiftedCodes.Add(binding.Code);
                }
            }
        }

        if (shiftedCodes.Count == 0)
        {
            return Array.Empty<InputAction>();
        }

        var shadowed = new List<InputAction>();
        foreach (InputAction action in actions)
        {
            foreach (Binding binding in BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, action))
            {
                if (binding.Device == BindingDevice.Keyboard
                    && !binding.Shift
                    && shiftedCodes.Contains(binding.Code))
                {
                    shadowed.Add(action);
                    break;
                }
            }
        }

        return shadowed.ToArray();
    }
}