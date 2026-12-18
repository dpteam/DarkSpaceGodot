using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.UI.Widgets;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Input;

/// <summary>
/// Экранный тач-оверлей Phase 1: два виртуальных стика и кнопки действий
/// (взаимодействие/назад/подтверждение/карта/пауза) для полёта, поверхности и хаба.
/// </summary>
/// <remarks>
/// <para>
/// Рисуется кодом в стиле PS1 (<see cref="ThemeDB.FallbackFont"/>, 1 px рамки, без ассетов и
/// новых сцен) поверх той же сцены мира — это не «сцена-разделитель», а обычный слой ввода
/// бесшовного мира: полёт, посадка и хаб используют один оверлей с разной семантикой стиков.
/// </para>
/// <para>
/// Мышь и клавиатура не затрагиваются: оверлей обрабатывает только
/// <see cref="InputEventScreenTouch"/>/<see cref="InputEventScreenDrag"/>, игнорирует
/// синтетическую мышь из тача (<see cref="InputEvent.DeviceIdEmulation"/>) и не перехватывает
/// обычные события. Раскладка, хит-тест и математика стиков — в чистом
/// <see cref="TouchControlsLayout"/>; здесь только координаты, отрисовка и проброс в InputMap.
/// </para>
/// </remarks>
public partial class TouchControlsOverlay : Control
{
    private const int AppFocusOutNotification = 2018;
    private const int LabelFontSize = 8;
    private const int TitleFontSize = 8;
    private const float RingPointCount = 28f;
    private const float LineWidth = 1.0f;

    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);

    private readonly TouchControlsPointerTracker _tracker = new();
    private readonly TouchActionReleases _pendingReleases = new();
    private TouchControlsSettings _settings = new();
    private TouchControlsFrame _frame;
    private TouchControlsMode _mode = TouchControlsMode.Flight;
    private Vector2 _layoutSize;
    private bool _active;
    private bool _layoutDirty = true;

    /// <summary>Создаёт оверлей с пустой раскладкой (кадр появится после <c>_Ready</c>/изменения размера).</summary>
    public TouchControlsOverlay()
    {
        _frame = TouchControlsLayout.Build(TouchControlsMode.Flight, _settings, 0f, 0f);
    }

    /// <summary>Нажата ли кнопка оверлея (событие приходит на касание, до отпускания).</summary>
    public event Action<TouchWidgetId>? ButtonPressed;

    /// <summary>Активен ли оверлей: показывается, обрабатывает касания и пробрасывает действия.</summary>
    public bool Active
    {
        get => _active;
        set
        {
            if (_active == value)
            {
                return;
            }

            _active = value;
            Visible = value;
            if (!value)
            {
                ReleaseAll();
            }
            else
            {
                _layoutDirty = true;
            }

            QueueRedraw();
        }
    }

    /// <summary>Режим экрана (полёт/поверхность/хаб) — меняет подписи и семантику стиков у хоста.</summary>
    public TouchControlsMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value)
            {
                return;
            }

            _mode = value;
            _layoutDirty = true;
            QueueRedraw();
        }
    }

    /// <summary>Настройки оверлея (масштаб, прозрачность, мёртвая зона, чувствительность, левая рука).</summary>
    public TouchControlsSettings Settings
    {
        get => _settings;
        set
        {
            _settings = (value ?? new TouchControlsSettings()).Clone();
            _settings.Normalize();
            _tracker.Settings = _settings;
            _layoutDirty = true;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Пробрасывать ли нажатия кнопок в общий InputMap (<c>Input.ActionPress</c>).
    /// По умолчанию включено: игры/панели читают те же действия, что и с клавиатуры.
    /// </summary>
    public bool EmitInputActions { get; set; } = true;

    /// <summary>Текущая раскладка (координаты канваса, безопасная зона, элементы).</summary>
    public TouchControlsFrame Frame => _frame;

    /// <summary>Вектор основного стика (движение/тангаж-рыскание).</summary>
    public TouchStickVector PrimaryStick => _tracker.GetStick(TouchWidgetId.StickPrimary);

    /// <summary>Вектор второго стика (обзор/тяга-крен).</summary>
    public TouchStickVector SecondaryStick => _tracker.GetStick(TouchWidgetId.StickSecondary);

    /// <summary>Сколько пальцев сейчас держат элементы оверлея.</summary>
    public int ActivePointers => _tracker.ActiveCount;

    /// <summary>
    /// Есть ли на устройстве тач (Android/портативка) — по этому признаку хост включает оверлей
    /// автоматически; в headless и на ПК без тача возвращает <see langword="false"/>.
    /// </summary>
    /// <returns><see langword="true"/>, если доступен сенсорный ввод.</returns>
    public static bool IsTouchEnvironment()
    {
        if (DisplayServer.GetName() == "headless")
        {
            return false;
        }

        return DisplayServer.IsTouchscreenAvailable() || OS.HasFeature("mobile");
    }

    /// <summary>Применяет настройки и перестраивает раскладку (после изменения в панели настроек).</summary>
    /// <param name="settings">Новые настройки (копируются и клампятся).</param>
    public void ApplySettings(TouchControlsSettings settings) => Settings = settings;

    /// <summary>Сбрасывает все касания и отпускает эмулированные действия ввода (потеря фокуса, пауза).</summary>
    /// <remarks>
    /// Отпускания не выбрасываются: они уходят в движок следующим кадром через очередь
    /// (<see cref="TouchActionReleases"/>). Иначе нажатие, которым открыли модалку/паузу,
    /// оставалось бы «зажатым» в <c>Input</c> навсегда — вместе с release-гейтом <c>Controls</c>.
    /// </remarks>
    public void ReleaseAll()
    {
        IReadOnlyList<TouchWidgetId> released = _tracker.ReleaseAll();
        for (int i = 0; i < released.Count; i++)
        {
            ReleaseAction(released[i]);
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        // Узел выгружается: отложенные отпускания уже некому отправить в _Process.
        IReadOnlyList<TouchWidgetId> released = _tracker.ReleaseAll();
        for (int i = 0; i < released.Count; i++)
        {
            ReleaseAction(released[i]);
        }

        FlushPendingReleases();
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        _tracker.Settings = _settings;
        _layoutDirty = true;
        _active = _settings.Enabled && IsTouchEnvironment();
        Visible = _active;
        RebuildLayout();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Отпускания уходят в движок даже если оверлей уже скрыт: иначе нажатие залипнет.
        FlushPendingReleases();

        if (!_active)
        {
            return;
        }

        if (_layoutDirty || _layoutSize != Size)
        {
            RebuildLayout();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_active || !IsVisibleInTree())
        {
            return;
        }

        // Тач уже обработан явно: синтетическая мышь движка не должна дублировать нажатия.
        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        switch (@event)
        {
            case InputEventScreenTouch touch:
                HandleTouch(touch.Index, touch.Pressed, PointerGestureTracker.ToLocal(this, touch.Position));
                break;
            case InputEventScreenDrag drag:
                HandleDrag(drag.Index, PointerGestureTracker.ToLocal(this, drag.Position));
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_active || _frame.IsEmpty)
        {
            return;
        }

        float alpha = _settings.Opacity;
        Font font = ThemeDB.FallbackFont;

        for (int i = 0; i < _frame.Widgets.Count; i++)
        {
            TouchWidget widget = _frame.Widgets[i];
            if (widget.IsStick)
            {
                DrawStick(widget, alpha);
            }
            else
            {
                DrawButton(font, widget, alpha);
            }
        }

        TouchRect usable = _frame.UsableRect;
        DrawString(
            font,
            new Vector2(usable.Left + 2f, usable.Top + TitleFontSize),
            $"ТАЧ: {TouchControlsLabels.ModeTitle(_mode)}",
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            WithAlpha(ColCyan, alpha * 0.6f));
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what == AppFocusOutNotification)
        {
            ReleaseAll();
        }
    }

    private void HandleTouch(int pointerId, bool pressed, Vector2 local)
    {
        if (pressed)
        {
            TouchPointerUpdate? down = _tracker.Down(_frame, pointerId, local.X, local.Y);
            if (down is null)
            {
                return;
            }

            if (TouchControlsLabels.IsButton(down.Value.Widget))
            {
                PressAction(down.Value.Widget);
                ButtonPressed?.Invoke(down.Value.Widget);
            }

            // Касание принадлежит оверлею: нижние панели не должны обработать его повторно.
            GetViewport().SetInputAsHandled();
        }
        else
        {
            TouchPointerUpdate? up = _tracker.Up(pointerId);
            if (up is null)
            {
                return;
            }

            ReleaseAction(up.Value.Widget);
            GetViewport().SetInputAsHandled();
        }

        QueueRedraw();
    }

    private void HandleDrag(int pointerId, Vector2 local)
    {
        if (_tracker.Move(pointerId, local.X, local.Y) is null)
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        QueueRedraw();
    }

    private void PressAction(TouchWidgetId widget)
    {
        if (!EmitInputActions || !TouchControlsLabels.IsButton(widget))
        {
            return;
        }

        string actionName = TouchControlsLabels.Action(widget).ToActionName();
        // Отложенное отпускание снимает ранее поставленное, чтобы не «залипнуть» на повторе.
        _pendingReleases.Cancel(widget);
        GodotInput.ActionPress(actionName);
    }

    private void ReleaseAction(TouchWidgetId widget)
    {
        if (!EmitInputActions || !TouchControlsLabels.IsButton(widget))
        {
            return;
        }

        // Отпускание кадра-следующего: короткий тап не теряется между опросами хоста.
        _pendingReleases.Enqueue(widget);
    }

    /// <summary>Отправляет в движок все отложенные отпускания (ровно один раз на действие).</summary>
    private void FlushPendingReleases()
    {
        if (_pendingReleases.Count == 0)
        {
            return;
        }

        InputAction[] pending = _pendingReleases.TakeAll();
        for (int i = 0; i < pending.Length; i++)
        {
            GodotInput.ActionRelease(pending[i].ToActionName());
        }
    }

    private void RebuildLayout()
    {
        Vector2 size = Size;
        _layoutSize = size;
        _layoutDirty = false;
        if (size.X <= 0f || size.Y <= 0f)
        {
            _frame = TouchControlsLayout.Build(_mode, _settings, 0f, 0f);
            QueueRedraw();
            return;
        }

        _frame = TouchControlsLayout.Build(_mode, _settings, size.X, size.Y, ReadSafeInsets(size));
        QueueRedraw();
    }

    /// <summary>
    /// Безопасная зона устройства (вырез/жестовая полоса) в координатах канваса. В headless
    /// и на ПК Godot возвращает полный экран, поэтому отступы нулевые.
    /// </summary>
    private static TouchInsets ReadSafeInsets(Vector2 frameSize)
    {
        if (DisplayServer.GetName() == "headless")
        {
            return TouchInsets.Zero;
        }

        Vector2I screen = DisplayServer.ScreenGetSize();
        if (screen.X <= 0 || screen.Y <= 0)
        {
            return TouchInsets.Zero;
        }

        Rect2I safe = DisplayServer.GetDisplaySafeArea();
        // GetDisplaySafeArea отдаёт абсолютный прямоугольник экрана: считаем отступы от его краёв.
        float left = safe.Position.X;
        float top = safe.Position.Y;
        float right = screen.X - safe.Position.X - safe.Size.X;
        float bottom = screen.Y - safe.Position.Y - safe.Size.Y;
        return TouchControlsLayout.ConvertSafeInsets(
            left,
            top,
            right,
            bottom,
            screen.X,
            screen.Y,
            frameSize.X,
            frameSize.Y);
    }

    private void DrawStick(TouchWidget widget, float alpha)
    {
        var center = new Vector2(widget.CenterX, widget.CenterY);
        bool held = _tracker.IsHeld(widget.Id);
        float ringAlpha = alpha * (held ? 0.95f : 0.5f);

        DrawArc(center, widget.Radius, 0f, Mathf.Tau, (int)RingPointCount, WithAlpha(ColCyan, ringAlpha), LineWidth);
        DrawArc(
            center,
            widget.Radius * 0.5f,
            0f,
            Mathf.Tau,
            (int)RingPointCount,
            WithAlpha(ColCyan, ringAlpha * 0.35f),
            LineWidth);

        TouchStickVector stick = _tracker.GetStick(widget.Id);
        if (!stick.IsIdle)
        {
            // Нуб идёт по вектору стика: он уже нормализован (мёртвая зона/кривая учтены).
            var nub = center + (new Vector2(stick.X, stick.Y) * widget.Radius);
            DrawCircle(nub, MathF.Max(4f, widget.Radius * 0.28f), WithAlpha(ColCyanBright, alpha * 0.85f));
        }
        else
        {
            DrawCircle(center, MathF.Max(2f, widget.Radius * 0.12f), WithAlpha(ColCyan, alpha * 0.6f));
        }
    }

    private void DrawButton(Font font, TouchWidget widget, float alpha)
    {
        var rect = new Rect2(widget.Rect.X, widget.Rect.Y, widget.Rect.Width, widget.Rect.Height);
        bool held = _tracker.IsHeld(widget.Id);
        Color border = held ? WithAlpha(ColAmber, alpha) : WithAlpha(ColCyan, alpha * 0.6f);
        DrawRect(rect, WithAlpha(ColDark, alpha * (held ? 0.85f : 0.55f)));
        DrawRect(rect, border, false, LineWidth);

        string label = TouchControlsLabels.Label(widget.Id);
        if (label.Length == 0)
        {
            return;
        }

        Vector2 size = font.GetStringSize(label, HorizontalAlignment.Left, -1f, LabelFontSize);
        var position = new Vector2(
            widget.CenterX - (size.X * 0.5f),
            widget.CenterY + (size.Y * 0.35f));
        DrawString(
            font,
            position,
            label,
            HorizontalAlignment.Left,
            -1f,
            LabelFontSize,
            WithAlpha(held ? ColAmber : ColCyanBright, alpha));
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        return new Color(color.R, color.G, color.B, Mathf.Clamp(alpha, 0f, 1f));
    }
}