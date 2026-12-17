using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Единая точка настройки формы указателя: «рука» на всех кнопках и кликабельных элементах,
/// стрелка на disabled и фоне, родная I-beam в текстовых полях.
/// </summary>
/// <remarks>
/// <para>
/// Правило игры живёт в <see cref="CursorPolicy"/> (engine-free), а этот слой только собирает
/// факты из дерева Godot и применяет решение. Роутер — один <see cref="Node"/> на всё дерево;
/// он ставится лениво из autoload <c>Controls</c> и каждый кадр смотрит только
/// <see cref="Viewport.GuiGetHoveredControl"/>, то есть работает за O(1) и не обходит сцены.
/// </para>
/// <para>
/// Ничего не нужно настраивать на новых кнопках: <c>Button</c>, <c>PsxMenuButton</c>,
/// <c>CheckButton</c>, <c>OptionButton</c>, <c>TextureButton</c>, <c>HSlider</c>,
/// <c>ItemList</c>, <c>Tree</c>, <c>TabBar</c> получают «руку» автоматически. Custom-панели,
/// которые рисуют строки сами, реализуют <see cref="IUiHandTarget"/>; 3D-интерактивы хаба зовут
/// <see cref="SetHoverOverride"/>. Текстовые поля <c>LineEdit</c>/<c>TextEdit</c> не трогаются:
/// их I-beam важнее руки.
/// </para>
/// <para>
/// Сброс гарантирован: когда панель закрывается, курсор уходит с кнопки или сцена меняется,
/// <see cref="Viewport.GuiGetHoveredControl"/> перестаёт возвращать элемент, и форма возвращается
/// к стрелке. При захвате мыши (полёт), потере фокуса окна и на портале/загрузке «рука» тоже
/// снимается принудительно.
/// </para>
/// </remarks>
public static class UiCursor
{
    private const string RouterName = "UiCursorRouter";

    private static UiCursorRouter? _router;

    /// <summary>Установлен ли роутер в текущем дереве сцены.</summary>
    public static bool IsInstalled => _router is not null && GodotObject.IsInstanceValid(_router);

    /// <summary>
    /// Ставит роутер курсора, если его ещё нет. Вызывается из autoload <c>Controls</c>;
    /// повторные вызовы безопасны.
    /// </summary>
    /// <param name="host">Узел, которому подчиняется роутер (живёт столько же).</param>
    public static void Install(Node host)
    {
        if (host is null || !GodotObject.IsInstanceValid(host))
        {
            return;
        }

        if (IsInstalled && _router!.GetParent() == host)
        {
            return;
        }

        if (IsInstalled)
        {
            _router!.QueueFree();
        }

        _router = new UiCursorRouter { Name = RouterName };
        host.AddChild(_router);
    }

    /// <summary>
    /// Сообщает, что указатель сейчас над 3D-интерактивом (или иным не-Control элементом),
    /// и «руку» нужно показать принудительно.
    /// </summary>
    /// <param name="owner">Владелец состояния (узел); после его удаления флаг снимается сам.</param>
    /// <param name="active">Наведение активно.</param>
    public static void SetHoverOverride(Node owner, bool active) => _router?.SetHoverOverride(owner, active);

    /// <summary>Снимает все наведения, накопленные 3D-хабом и панелями.</summary>
    public static void ClearHoverOverrides() => _router?.ClearHoverOverrides();

    /// <summary>Немедленно возвращает стрелку и забывает удержанный элемент (смена сцены, портал).</summary>
    public static void Reset() => _router?.ResetApplied();
}