using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Emotes;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Колесо быстрых пингов экипажа (PS1, 640×480): радиальное меню из 6 секторов
/// («Сюда», «Цель», «Опасность», «Нужна помощь», «Спасибо», «Есть»).
/// Открывается по нажатию <see cref="InputAction.FlightPing"/> в сетевом полёте;
/// выбор — мышь/стрелки/WASD/цифры 1–6/D-pad/левый стик, подтверждение — Enter/A/ЛКМ,
/// отмена — Esc/B/ПКМ (или повторное P). Полётный ввод на время колеса блокирует владелец.
/// </summary>
public partial class PingWheelPanel : Control
{
    private const float OuterRadius = 142f;
    private const float InnerRadius = 62f;

    private bool _isOpen;
    private int _selected;
    private float _openAnim;
    private Vector2 _mouseAim;
    private Vector2 _stick;

    /// <summary>Открыто ли сейчас колесо пингов.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущий выбранный сектор (0 — верх, далее по часовой стрелке).</summary>
    public int SelectedIndex => _selected;

    /// <summary>Определение пинга под курсором колеса.</summary>
    public PingMarkerDefinition? SelectedDefinition => PingMarkerCatalog.Get(_selected);

    /// <summary>Игрок подтвердил пинг (после выбора).</summary>
    public event Action<PingMarkerKind>? PingChosen;

    /// <summary>Колесо закрыто без выбора (Esc/B/ПКМ/P).</summary>
    public event Action? Cancelled;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        Visible = true;
    }

    /// <summary>Открывает колесо пингов с указанным начальным сектором.</summary>
    /// <param name="initialIndex">Начальный индекс сектора (нормализуется).</param>
    public void Open(int initialIndex = 0)
    {
        _isOpen = true;
        _selected = PingMarkerCatalog.NormalizeIndex(initialIndex);
        _openAnim = 0f;
        _mouseAim = Vector2.Zero;
        _stick = Vector2.Zero;
        QueueRedraw();
    }

    /// <summary>Закрывает колесо без выбора (если оно открыто).</summary>
    public void Cancel()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        AudioDirector.PlayUi(UiCue.Back, -4f);
        Cancelled?.Invoke();
        QueueRedraw();
    }

    /// <summary>Мгновенно закрывает колесо без звука и событий (пауза, сводка, стыковка).</summary>
    public void Dismiss()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        QueueRedraw();
    }

    /// <summary>Подтверждает выбранный пинг (если колесо открыто).</summary>
    public void Confirm()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        PingMarkerDefinition? definition = PingMarkerCatalog.Get(_selected);
        if (definition != null)
        {
            AudioDirector.PlayUi(UiCue.Confirm, -2f);
            PingChosen?.Invoke(definition.Kind);
        }

        QueueRedraw();
    }

    /// <summary>Выбирает сектор по направлению (мышь/стрелки/стик).</summary>
    /// <param name="dx">Горизонтальная компонента (вправо &gt; 0).</param>
    /// <param name="dy">Вертикальная компонента (вниз &gt; 0).</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectByDirection(float dx, float dy)
    {
        if (!_isOpen)
        {
            return false;
        }

        int? slot = EmoteWheelMath.SelectSlot(dx, dy, PingMarkerCatalog.Count);
        if (slot is null || slot.Value == _selected)
        {
            return false;
        }

        _selected = slot.Value;
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
        return true;
    }

    /// <summary>Выбирает сектор по индексу (цифры 1–6, клик по сектору).</summary>
    /// <param name="index">Индекс сектора.</param>
    public void SelectIndex(int index)
    {
        if (!_isOpen)
        {
            return;
        }

        int normalized = PingMarkerCatalog.NormalizeIndex(index);
        if (normalized != _selected)
        {
            _selected = normalized;
            AudioDirector.PlayUi(UiCue.Hover, -6f);
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            return;
        }

        _openAnim = MathF.Min(1f, _openAnim + ((float)delta * 7.5f));
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                HandleKey(code);
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventMouseMotion motion:
                _mouseAim += motion.Relative;
                if (_mouseAim.Length() >= 16f)
                {
                    SelectByDirection(_mouseAim.X, _mouseAim.Y);
                }

                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventMouseButton button when button.Pressed:
                if (button.ButtonIndex == MouseButton.Left)
                {
                    Confirm();
                }
                else if (button.ButtonIndex == MouseButton.Right)
                {
                    Cancel();
                }

                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventJoypadButton joy when joy.Pressed:
                HandleJoyButton(joy.ButtonIndex);
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventJoypadMotion motion:
                if (motion.Axis == JoyAxis.LeftX)
                {
                    _stick.X = motion.AxisValue;
                }
                else if (motion.Axis == JoyAxis.LeftY)
                {
                    _stick.Y = motion.AxisValue;
                }
                else
                {
                    break;
                }

                if (_stick.Length() >= 0.55f)
                {
                    SelectByDirection(_stick.X, _stick.Y);
                }

                GetViewport()?.SetInputAsHandled();
                break;
        }
    }

    private void HandleKey(Key code)
    {
        switch (code)
        {
            case Key.Escape:
            case Key.P:
                Cancel();
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                Confirm();
                return;
            case Key.Up:
            case Key.W:
                SelectByDirection(0f, -1f);
                return;
            case Key.Right:
            case Key.D:
                SelectByDirection(1f, 0f);
                return;
            case Key.Down:
            case Key.S:
                SelectByDirection(0f, 1f);
                return;
            case Key.Left:
            case Key.A:
                SelectByDirection(-1f, 0f);
                return;
            case Key.Key1:
            case Key.Kp1:
                SelectIndex(0);
                Confirm();
                return;
            case Key.Key2:
            case Key.Kp2:
                SelectIndex(1);
                Confirm();
                return;
            case Key.Key3:
            case Key.Kp3:
                SelectIndex(2);
                Confirm();
                return;
            case Key.Key4:
            case Key.Kp4:
                SelectIndex(3);
                Confirm();
                return;
            case Key.Key5:
            case Key.Kp5:
                SelectIndex(4);
                Confirm();
                return;
            case Key.Key6:
            case Key.Kp6:
                SelectIndex(5);
                Confirm();
                return;
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.A:
                Confirm();
                break;
            case JoyButton.B:
                Cancel();
                break;
            case JoyButton.DpadUp:
                SelectByDirection(0f, -1f);
                break;
            case JoyButton.DpadRight:
                SelectByDirection(1f, 0f);
                break;
            case JoyButton.DpadDown:
                SelectByDirection(0f, 1f);
                break;
            case JoyButton.DpadLeft:
                SelectByDirection(-1f, 0f);
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        DrawWheel(font, size);
    }

    private void DrawWheel(Font font, Vector2 size)
    {
        float anim = EaseOutCubic(Mathf.Clamp(_openAnim, 0f, 1f));
        Vector2 center = new(size.X * 0.5f, (size.Y * 0.5f) + 6f);
        float outer = OuterRadius * (0.88f + (0.12f * anim));
        float inner = InnerRadius * (0.88f + (0.12f * anim));
        float alpha = anim;

        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.01f, 0.015f, 0.03f, 0.62f * alpha));

        DrawString(
            font,
            new Vector2(0f, 48f),
            "ПИНГ-МАЯК ЭКИПАЖУ",
            HorizontalAlignment.Center,
            size.X,
            15,
            new Color(0.86f, 0.95f, 1f, alpha));

        DrawString(
            font,
            new Vector2(0f, 63f),
            "быстрый сигнал без микрофона — маркер увидят все",
            HorizontalAlignment.Center,
            size.X,
            9,
            new Color(0.58f, 0.72f, 0.82f, alpha));

        int count = PingMarkerCatalog.Count;
        float step = Mathf.Tau / Math.Max(1, count);
        const int arcSegments = 6;

        for (int i = 0; i < count; i++)
        {
            PingMarkerDefinition definition = PingMarkerCatalog.Items[i];
            bool selected = i == _selected;
            Color baseColor = Rgb(definition.Rgb);
            float centerAngle = EmoteWheelMath.SlotCenterAngle(i, count);
            float a0 = centerAngle - (step * 0.5f) + 0.035f;
            float a1 = centerAngle + (step * 0.5f) - 0.035f;

            var points = new Vector2[(arcSegments + 1) * 2];
            for (int s = 0; s <= arcSegments; s++)
            {
                float a = a0 + ((a1 - a0) * s / arcSegments);
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                points[s] = center + (dir * inner);
                points[(arcSegments * 2) + 1 - s] = center + (dir * outer);
            }

            Color fill = selected
                ? new Color(baseColor.R, baseColor.G, baseColor.B, 0.9f * alpha)
                : new Color(baseColor.R * 0.32f, baseColor.G * 0.34f, baseColor.B * 0.4f, 0.86f * alpha);
            DrawColoredPolygon(points, fill);

            var outline = new Vector2[(arcSegments + 1) * 2 + 2];
            Array.Copy(points, outline, points.Length);
            outline[^2] = points[0];
            outline[^1] = points[0];
            Color border = selected
                ? new Color(1f, 1f, 0.92f, 0.95f * alpha)
                : new Color(0.55f, 0.72f, 0.86f, 0.4f * alpha);
            DrawPolyline(outline, border, selected ? 2.2f : 1.0f);

            if (selected)
            {
                float pulse = 0.5f + (0.5f * Mathf.Sin((float)Time.GetTicksMsec() * 0.006f));
                DrawArc(center, outer + 3f + (pulse * 1.2f), a0, a1, 10, new Color(1f, 0.96f, 0.7f, 0.7f * alpha), 2f);
            }

            var midDir = new Vector2(Mathf.Cos(centerAngle), Mathf.Sin(centerAngle));
            Vector2 labelPos = center + (midDir * ((inner + outer) * 0.5f));
            string label = StationHubUiTheme.FitSingleLine(font, definition.ShortLabel, (outer - inner) * 1.15f, 9);
            Vector2 labelSize = font.GetStringSize(label, HorizontalAlignment.Left, -1f, 9);
            Color textColor = selected
                ? new Color(0.02f, 0.03f, 0.05f, alpha)
                : new Color(0.94f, 0.98f, 1f, 0.9f * alpha);
            DrawString(
                font,
                labelPos + new Vector2(-(labelSize.X * 0.5f), 3f),
                label,
                HorizontalAlignment.Left,
                -1f,
                9,
                textColor);

            string number = (i + 1).ToString();
            Vector2 numSize = font.GetStringSize(number, HorizontalAlignment.Left, -1f, 8);
            DrawString(
                font,
                center + (midDir * (outer - 17f)) + new Vector2(-(numSize.X * 0.5f), 3f),
                number,
                HorizontalAlignment.Left,
                -1f,
                8,
                selected ? new Color(0.05f, 0.07f, 0.1f, 0.9f * alpha) : new Color(0.72f, 0.82f, 0.9f, 0.75f * alpha));
        }

        PingMarkerDefinition? selectedDefinition = PingMarkerCatalog.Get(_selected);
        Color selectedColor = selectedDefinition != null ? Rgb(selectedDefinition.Rgb) : new Color(0.6f, 0.85f, 1f);
        DrawCircle(center, inner - 4f, new Color(0.02f, 0.03f, 0.055f, 0.96f * alpha));
        DrawArc(center, inner - 4f, 0f, Mathf.Tau, 36, new Color(selectedColor.R, selectedColor.G, selectedColor.B, 0.9f * alpha), 2f);
        if (selectedDefinition != null)
        {
            string title = StationHubUiTheme.FitSingleLine(font, selectedDefinition.Title.ToUpperInvariant(), (inner - 8f) * 2f, 12);
            DrawString(
                font,
                new Vector2(center.X - inner, center.Y - 16f),
                title,
                HorizontalAlignment.Center,
                inner * 2f,
                12,
                new Color(1f, 1f, 1f, alpha));

            string desc = StationHubUiTheme.FitMultiline(
                font,
                selectedDefinition.Description,
                (inner - 8f) * 2f,
                8,
                3,
                out _);
            DrawMultilineString(
                font,
                new Vector2(center.X - inner + 6f, center.Y - 1f),
                desc,
                HorizontalAlignment.Center,
                (inner - 6f) * 2f,
                8,
                3,
                new Color(0.78f, 0.88f, 0.95f, 0.95f * alpha));
        }

        bool pad = Controls.HintDevice != InputDeviceKind.KeyboardMouse;
        string hint = pad
            ? "D-pad/стик — выбор · A — отправить · B — отмена"
            : "мышь / стрелки / 1–6 — выбор · [Enter]/[ЛКМ] — отправить · [Esc]/[ПКМ] — отмена";
        DrawString(
            font,
            new Vector2(0f, size.Y - 34f),
            hint,
            HorizontalAlignment.Center,
            size.X,
            9,
            new Color(0.74f, 0.88f, 0.96f, 0.95f * alpha));
    }

    private static Color Rgb(uint rgb) => new(
        ((rgb >> 16) & 0xFF) / 255f,
        ((rgb >> 8) & 0xFF) / 255f,
        (rgb & 0xFF) / 255f);

    private static float EaseOutCubic(float t)
    {
        float inv = 1f - t;
        return 1f - (inv * inv * inv);
    }
}
