using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Input;

/// <summary>
/// Действия, для которых навигация списков держит автоповтор (<c>Controls.RepeatPressed</c>).
/// </summary>
/// <remarks>
/// Автоповтор считает только <c>Controls</c>, но список живёт в ядре, чтобы его можно было
/// проверить unit-тестом и сверить с реальными вызовами <c>RepeatPressed</c> в панелях:
/// если панель просит повтор для действия, которого нет в наборе, удержание кнопки молча
/// превращается в одиночное нажатие (так «проваливались» LT/RT в карте станции).
/// </remarks>
public static class InputRepeatRules
{
    private static readonly InputAction[] Repeatable =
    {
        InputAction.UiUp,
        InputAction.UiDown,
        InputAction.UiLeft,
        InputAction.UiRight,
        InputAction.UiPageUp,
        InputAction.UiPageDown,
    };

    /// <summary>Действия с автоповтором (в порядке объявления).</summary>
    public static IReadOnlyList<InputAction> RepeatableActions => Repeatable;

    /// <summary>Есть ли у действия автоповтор.</summary>
    /// <param name="action">Проверяемое действие.</param>
    /// <returns><see langword="true"/>, если удержание кнопки двигает список дальше.</returns>
    public static bool IsRepeatable(InputAction action)
    {
        for (int i = 0; i < Repeatable.Length; i++)
        {
            if (Repeatable[i] == action)
            {
                return true;
            }
        }

        return false;
    }
}