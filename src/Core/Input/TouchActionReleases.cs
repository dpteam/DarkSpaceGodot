using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Input;

/// <summary>
/// Очередь отложенных отпусканий кнопок тач-оверлея: кнопка нажата через
/// <c>Input.ActionPress</c>, а отпускание уходит в движок следующим кадром, чтобы короткий тап
/// не потерялся между опросами хоста.
/// </summary>
/// <remarks>
/// <para>
/// Очередь — единственный владелец отложенных отпусканий. Оверлей обязан забирать их через
/// <see cref="TakeAll"/> и отдавать в <c>Input.ActionRelease</c>: если отпускание «выбросить»
/// (например, очистить очередь при скрытии оверлея), действие останется нажатым в движке
/// навсегда — залипнут Esc/Tab/Enter, а release-гейт <c>Controls</c> больше не снимется.
/// </para>
/// <para>
/// Без времени, случайности и Godot-типов: порядок — порядок постановки, повторное отпускание
/// того же действия не дублируется.
/// </para>
/// </remarks>
public sealed class TouchActionReleases
{
    private readonly List<InputAction> _pending = new(4);

    /// <summary>Сколько отпусканий ждёт отправки в движок.</summary>
    public int Count => _pending.Count;

    /// <summary>Ставит отпускание действия кнопки в очередь (повторное — без дубля).</summary>
    /// <param name="widget">Элемент оверлея; для стика отпускание не ставится.</param>
    /// <returns><see langword="true"/>, если действие добавлено в очередь.</returns>
    public bool Enqueue(TouchWidgetId widget)
    {
        if (!TouchControlsLabels.IsButton(widget))
        {
            return false;
        }

        return EnqueueAction(TouchControlsLabels.Action(widget));
    }

    /// <summary>Ставит отпускание действия в очередь напрямую.</summary>
    /// <param name="action">Действие, которое нужно отпустить.</param>
    /// <returns><see langword="true"/>, если действие добавлено в очередь.</returns>
    public bool EnqueueAction(InputAction action)
    {
        for (int i = 0; i < _pending.Count; i++)
        {
            if (_pending[i] == action)
            {
                return false;
            }
        }

        _pending.Add(action);
        return true;
    }

    /// <summary>
    /// Снимает отложенное отпускание: кнопку нажали снова раньше, чем очередь отправили
    /// в движок, поэтому старое отпускание не должно погасить новое нажатие.
    /// </summary>
    /// <param name="widget">Элемент оверлея.</param>
    /// <returns><see langword="true"/>, если отпускание было в очереди.</returns>
    public bool Cancel(TouchWidgetId widget)
        => TouchControlsLabels.IsButton(widget) && CancelAction(TouchControlsLabels.Action(widget));

    /// <summary>Снимает отложенное отпускание действия.</summary>
    /// <param name="action">Действие.</param>
    /// <returns><see langword="true"/>, если отпускание было в очереди.</returns>
    public bool CancelAction(InputAction action) => _pending.Remove(action);

    /// <summary>
    /// Забирает все отложенные действия (в порядке постановки) и очищает очередь.
    /// Пустой массив, если отпускать нечего — без аллокации на каждом кадре.
    /// </summary>
    /// <returns>Действия, которые нужно отправить в <c>Input.ActionRelease</c>.</returns>
    public InputAction[] TakeAll()
    {
        if (_pending.Count == 0)
        {
            return Array.Empty<InputAction>();
        }

        InputAction[] actions = _pending.ToArray();
        _pending.Clear();
        return actions;
    }
}