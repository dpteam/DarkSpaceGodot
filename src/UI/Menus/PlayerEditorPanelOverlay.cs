using System;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Прозрачный для ввода слой поверх 3D-превью в <see cref="PlayerEditorPanel"/>: нужен, чтобы
/// нарисовать поверх дочернего <c>SubViewportContainer</c> видимый тумблер авто-вращения
/// подиума, не перехватывая мышь у панели (клик и наведение по-прежнему обрабатывает панель).
/// </summary>
internal sealed partial class PlayerEditorPanelOverlay : Control
{
    /// <summary>Отрисовка содержимого слоя; передаёт этот узел как <see cref="CanvasItem"/> для примитивов.</summary>
    public Action<CanvasItem>? DrawRequested { get; set; }

    /// <inheritdoc />
    public override void _Draw()
    {
        DrawRequested?.Invoke(this);
    }
}
