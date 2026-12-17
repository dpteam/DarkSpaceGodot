using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Служебный узел, который раз в кадр переводит элемент под курсором в форму из
/// <see cref="CursorPolicy"/>: «рука» для доступных кнопок, стрелка для disabled и фона.
/// </summary>
/// <remarks>
/// Создаётся через <see cref="UiCursor.Install"/> и живёт в дереве один. Ничего не сканирует
/// заранее: стоимость кадра — один <see cref="Viewport.GuiGetHoveredControl"/> плюс несколько
/// проверок типа. Форму ставит только тому элементу, который реально под курсором, и возвращает
/// стрелку, когда указатель уходит, — поэтому мышь в 640x480 и при растяжении окна ведёт себя
/// одинаково, а тач (он не наводит курсор) остаётся нетронутым.
/// </remarks>
internal sealed partial class UiCursorRouter : Node
{
    private readonly Dictionary<ulong, Node> _overrides = new();

    private Control? _applied;
    private Control.CursorShape _appliedShape = Control.CursorShape.Arrow;
    private bool _defaultIsHand;
    private bool _headless;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless");
        SetProcess(!_headless);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_headless)
        {
            return;
        }

        Viewport? viewport = GetViewport();
        if (viewport is null)
        {
            return;
        }

        Control? hovered = viewport.GuiGetHoveredControl();
        if (hovered is not null && !GodotObject.IsInstanceValid(hovered))
        {
            hovered = null;
        }

        bool overridden = PruneOverrides();
        TargetState state = Describe(hovered, overridden);
        var context = new CursorContext(
            HasTarget: state.Target is not null || overridden,
            Clickable: state.Clickable,
            Disabled: state.Disabled,
            TextInput: state.TextInput,
            PointerBlocked: Godot.Input.MouseMode != Godot.Input.MouseModeEnum.Visible);

        CursorIntent intent = CursorPolicy.Resolve(context);
        Apply(state.Target, intent);
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        // Alt-tab: удержанная «рука» не должна вернуться вместе с фокусом, её пересчитает _Process.
        if (what == NotificationWMWindowFocusOut || what == NotificationWMCloseRequest)
        {
            ResetApplied();
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        ResetApplied();
        _overrides.Clear();
    }

    /// <summary>Показывает «руку» независимо от Control-цели (3D-интерактивы хаба).</summary>
    /// <param name="owner">Владелец наведения.</param>
    /// <param name="active">Наведение активно.</param>
    public void SetHoverOverride(Node owner, bool active)
    {
        if (owner is null || !GodotObject.IsInstanceValid(owner))
        {
            return;
        }

        ulong id = owner.GetInstanceId();
        if (active)
        {
            _overrides[id] = owner;
        }
        else
        {
            _overrides.Remove(id);
        }
    }

    /// <summary>Снимает все наведения 3D-хаба и custom-панелей.</summary>
    public void ClearHoverOverrides() => _overrides.Clear();

    /// <summary>Возвращает элементу исходную форму и сбрасывает глобальную «руку».</summary>
    public void ResetApplied()
    {
        ReleaseApplied();
        SetDefaultHand(false);
    }

    private bool PruneOverrides()
    {
        if (_overrides.Count == 0)
        {
            return false;
        }

        List<ulong>? dead = null;
        foreach ((ulong id, Node owner) in _overrides)
        {
            if (!GodotObject.IsInstanceValid(owner))
            {
                (dead ??= new List<ulong>()).Add(id);
            }
        }

        if (dead is not null)
        {
            foreach (ulong id in dead)
            {
                _overrides.Remove(id);
            }
        }

        return _overrides.Count > 0;
    }

    private static TargetState Describe(Control? hovered, bool overridden)
    {
        if (overridden)
        {
            // 3D-хаб или строка custom-панели: указатель уже признан кликабельным.
            return new TargetState(hovered, true, false, false);
        }

        Control? current = hovered;
        while (current is not null)
        {
            switch (current)
            {
                case IUiHandTarget handTarget:
                    return new TargetState(current, handTarget.IsHandTarget(current.GetLocalMousePosition()), false, false);

                case BaseButton button:
                    return new TargetState(current, true, button.Disabled, false);

                case Slider slider:
                    return new TargetState(current, true, slider.Editable == false, false);

                case LineEdit:
                case TextEdit:
                    return new TargetState(current, false, false, true);

                case ItemList:
                case Tree:
                case TabBar:
                    return new TargetState(current, true, false, false);
            }

            current = current.GetParent() as Control;
        }

        return new TargetState(null, false, false, false);
    }

    private void Apply(Control? host, CursorIntent intent)
    {
        // Глобальная форма нужна только когда под курсором нет Control (3D-мир).
        SetDefaultHand(host is null && intent == CursorIntent.Hand);

        if (host is null || intent == CursorIntent.Native)
        {
            // Текстовое поле само задаёт I-beam — не трогаем его форму вообще.
            ReleaseApplied();
            return;
        }

        ApplyShape(host, intent == CursorIntent.Hand ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow);
    }

    /// <summary>
    /// Ставит форму цели: «руку» для доступного клика и стрелку для disabled/фона.
    /// При уходе указателя <see cref="ReleaseApplied"/> возвращает стрелку — исходную форму
    /// статически выставленных кнопок не восстанавливаем, иначе disabled-строка с
    /// <c>PointingHand</c> осталась бы «рукой».
    /// </summary>
    private void ApplyShape(Control control, Control.CursorShape shape)
    {
        if (ReferenceEquals(_applied, control))
        {
            if (_appliedShape != shape)
            {
                control.MouseDefaultCursorShape = shape;
                _appliedShape = shape;
            }

            return;
        }

        ReleaseApplied();
        control.MouseDefaultCursorShape = shape;
        _applied = control;
        _appliedShape = shape;
    }

    private void ReleaseApplied()
    {
        if (_applied is not null && GodotObject.IsInstanceValid(_applied))
        {
            _applied.MouseDefaultCursorShape = Control.CursorShape.Arrow;
        }

        _applied = null;
        _appliedShape = Control.CursorShape.Arrow;
    }

    private void SetDefaultHand(bool hand)
    {
        if (_defaultIsHand == hand)
        {
            return;
        }

        _defaultIsHand = hand;
        Godot.Input.SetDefaultCursorShape(hand ? Godot.Input.CursorShape.PointingHand : Godot.Input.CursorShape.Arrow);
    }

    /// <summary>Что нашлось под курсором: цель для смены формы и её свойства.</summary>
    private readonly record struct TargetState(Control? Target, bool Clickable, bool Disabled, bool TextInput);
}