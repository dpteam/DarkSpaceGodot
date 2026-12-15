using DarkSpace.Core.Input;
using Godot;

namespace DarkSpace.UI.Input;

/// <summary>
/// Read-only вкладка «Управление»: схема геймпада (Xbox/PS-глифы) и таблица привязок
/// для текущего устройства подсказок. Рисуется кодом в стиле PS1, ввод не перехватывает.
/// </summary>
public partial class ControlsTabView : Control
{
    private static readonly Color PanelBg = new(0.02f, 0.035f, 0.06f, 0.9f);
    private static readonly Color Border = new(0.0f, 0.7f, 0.8f, 0.55f);
    private static readonly Color Cyan = new(0.3f, 0.92f, 1.0f, 1f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color TextMain = new(0.82f, 0.89f, 0.95f, 1f);
    private static readonly Color TextDim = new(0.52f, 0.62f, 0.74f, 1f);
    private static readonly Color Amber = new(1f, 0.76f, 0.32f, 1f);

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, size), PanelBg);
        DrawRect(new Rect2(Vector2.Zero, size), Border, false, 1f);

        InputDeviceKind hintDevice = Controls.HintDevice;
        bool ascii = Controls.AsciiFallback;
        bool frontier = Controls.Settings.FlightProfile == FlightProfile.Frontier6DOF;
        InputDeviceKind diagramDevice = hintDevice == InputDeviceKind.KeyboardMouse
            ? InputDeviceKind.GamepadXbox
            : hintDevice;
        bool ps = diagramDevice == InputDeviceKind.GamepadPlayStation;
        string deviceTitle = hintDevice switch
        {
            InputDeviceKind.KeyboardMouse => "КЛАВИАТУРА + МЫШЬ",
            InputDeviceKind.GamepadPlayStation => "PLAYSTATION (DUALSENSE/DUALSHOCK)",
            InputDeviceKind.GamepadGeneric => "ГЕЙМПАД (XBOX-РАСКЛАДКА)",
            _ => "XBOX (XINPUT)",
        };
        DrawString(font, new Vector2(8f, 13f), "СХЕМА И ПРИВЯЗКИ · " + deviceTitle, HorizontalAlignment.Left, size.X - 16f, 9, Green);

        float diagramTop = 18f;
        const float diagramH = 118f;
        DrawControllerDiagram(font, new Rect2(4f, diagramTop, size.X - 8f, diagramH), ps, ascii, frontier);

        float y = diagramTop + diagramH + 12f;
        const int lineFont = 9;
        const float lineStep = 11f; // Все 12 строк геймпада помещаются при минимальной высоте схемы 274 px.
        foreach (string line in BuildTableLines(hintDevice, ascii, frontier))
        {
            if (y > size.Y - 4f)
            {
                break;
            }

            DrawString(
                font,
                new Vector2(8f, y),
                Fit(font, line, size.X - 16f, lineFont),
                HorizontalAlignment.Left,
                size.X - 16f,
                lineFont,
                TextMain);
            y += lineStep;
        }
    }

    private static string Fit(Font font, string text, float width, int fontSize)
    {
        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= width)
        {
            return text;
        }

        string result = text;
        while (result.Length > 3 && font.GetStringSize(result + "…", HorizontalAlignment.Left, -1f, fontSize).X > width)
        {
            result = result[..^1];
        }

        return result + "…";
    }

    private void DrawControllerDiagram(Font font, Rect2 area, bool ps, bool ascii, bool frontier)
    {
        float cx = area.Position.X + (area.Size.X * 0.5f);
        float top = area.Position.Y + 4f;
        var body = new Rect2(area.Position.X + 26f, top + 24f, area.Size.X - 52f, 62f);
        DrawRect(body, new Color(0.06f, 0.09f, 0.14f, 0.95f));
        DrawRect(body, new Color(0.25f, 0.45f, 0.58f, 0.9f), false, 1.5f);

        // Стики и D-pad.
        float lsX = body.Position.X + 46f;
        float lsY = body.Position.Y + 22f;
        float rsX = body.Position.X + body.Size.X - 76f;
        float rsY = body.Position.Y + 42f;
        DrawArc(new Vector2(lsX, lsY), 11f, 0f, Mathf.Tau, 18, Cyan, 1.5f);
        DrawArc(new Vector2(rsX, rsY), 11f, 0f, Mathf.Tau, 18, Cyan, 1.5f);
        DrawString(font, new Vector2(lsX - 8f, lsY + 3f), "LS", HorizontalAlignment.Left, -1f, 8, TextDim);
        DrawString(font, new Vector2(rsX - 8f, rsY + 3f), "RS", HorizontalAlignment.Left, -1f, 8, TextDim);

        float dpadX = body.Position.X + 84f;
        float dpadY = body.Position.Y + 44f;
        DrawRect(new Rect2(dpadX - 12f, dpadY - 4f, 24f, 8f), new Color(0.13f, 0.19f, 0.27f, 1f));
        DrawRect(new Rect2(dpadX - 4f, dpadY - 12f, 8f, 24f), new Color(0.13f, 0.19f, 0.27f, 1f));
        DrawString(font, new Vector2(dpadX - 18f, dpadY + 22f), "D-pad", HorizontalAlignment.Left, -1f, 8, TextDim);

        // Лицевые кнопки.
        float bx = body.Position.X + body.Size.X - 32f;
        float by = body.Position.Y + 18f;
        string gUp = PromptFormatter.Glyph(InputAction.FlightCascade, InputDeviceKind.GamepadPlayStation, ascii);
        string gDown = PromptFormatter.Glyph(InputAction.UiConfirm, InputDeviceKind.GamepadPlayStation, ascii);
        string gLeft = PromptFormatter.Glyph(InputAction.FlightSupercruise, InputDeviceKind.GamepadPlayStation, ascii);
        string gRight = PromptFormatter.Glyph(InputAction.UiBack, InputDeviceKind.GamepadPlayStation, ascii);
        DrawFaceButton(font, new Vector2(bx, by - 10f), ps ? gUp : "Y", Amber);
        DrawFaceButton(font, new Vector2(bx, by + 10f), ps ? gDown : "A", Green);
        DrawFaceButton(font, new Vector2(bx - 10f, by), ps ? gLeft : "X", Cyan);
        DrawFaceButton(font, new Vector2(bx + 10f, by), ps ? gRight : "B", new Color(1f, 0.45f, 0.4f, 1f));

        // Бамперы/триггеры сверху.
        DrawRect(new Rect2(body.Position.X + 14f, top + 4f, 46f, 14f), new Color(0.1f, 0.16f, 0.24f, 1f));
        DrawRect(new Rect2(body.Position.X + body.Size.X - 60f, top + 4f, 46f, 14f), new Color(0.1f, 0.16f, 0.24f, 1f));
        DrawString(font, new Vector2(body.Position.X + 18f, top + 14f), ps ? "L2/L1" : "LT/LB", HorizontalAlignment.Left, -1f, 8, TextDim);
        DrawString(font, new Vector2(body.Position.X + body.Size.X - 56f, top + 14f), ps ? "R2/R1" : "RT/RB", HorizontalAlignment.Left, -1f, 8, TextDim);

        // View/Create и Start/Options по центру.
        string viewLabel = ps ? "Create" : "View";
        string menuLabel = ps ? "Options" : "Start";
        string center = viewLabel + " · " + menuLabel;
        float centerW = font.GetStringSize(center, HorizontalAlignment.Left, -1f, 8).X;
        DrawString(font, new Vector2(area.Position.X + ((area.Size.X - centerW) * 0.5f), top + 14f), center, HorizontalAlignment.Left, -1f, 8, Cyan);

        string legend = frontier
            ? "A/✕ — подтвердить · B/○ — назад · X/□ и Y/△ только в ClassicElite"
            : "A/✕ — подтвердить · B/○ — назад · X/□ — суперкруиз · Y/△ — Каскадёр";
        DrawString(font, new Vector2(area.Position.X, top + 104f), legend,
            HorizontalAlignment.Center, area.Size.X, 8, TextDim);
    }

    private void DrawFaceButton(Font font, Vector2 center, string label, Color color)
    {
        DrawCircle(center, 7f, new Color(0.04f, 0.06f, 0.1f, 1f));
        DrawArc(center, 7f, 0f, Mathf.Tau, 16, color, 1.5f);
        float width = font.GetStringSize(label, HorizontalAlignment.Left, -1f, 8).X;
        DrawString(font, new Vector2(center.X - (width * 0.5f), center.Y + 3f), label, HorizontalAlignment.Left, -1f, 8, color);
    }

    private static string[] BuildTableLines(InputDeviceKind device, bool ascii, bool frontier)
    {
        string thrust = PromptFormatter.Format(frontier
            ? "Тяга: {thrust_forward} вперёд · {thrust_back} реверс"
            : "Тяга: {thrust_forward} вперёд · {thrust_back} торможение", device, ascii);
        string strafe = PromptFormatter.IsGamepad(device) ? "RS" : "стрелки";
        string modes = frontier
            ? $"Смещение: {strafe} по горизонтали и вертикали"
            : PromptFormatter.Format("Режимы: {supercruise} суперкруиз · {cascade} Каскадёр · {autonav} авто", device, ascii);

        if (device == InputDeviceKind.KeyboardMouse)
        {
            return new[]
            {
                PromptFormatter.Format("Полёт: {pitch_up}{pitch_down} {roll_left}{roll_right} {yaw_left}{yaw_right} + мышь", device, ascii),
                thrust,
                modes,
                PromptFormatter.Format("Цель/карта: {target_next} цель · {map} карта · {palette} команды", device, ascii),
                PromptFormatter.Format("Полёт: {land} посадка · {dock} стыковка · {interact} станция · {market} рынок · {board} доска", device, ascii),
                PromptFormatter.Format("Сервис: {refuel} заправка · {computer} ПК · {guide} путеводитель · {pause} меню", device, ascii),
                "Станция: WASD идти · мышь обзор · [Shift] бег · [Space] прыжок",
                PromptFormatter.Format("Станция: {interact} говорить/терминал · {guide} путеводитель · {pause} меню", device, ascii),
                "Панели: W/S или стрелки — выбор · [Enter] — принять/купить",
                PromptFormatter.Format("Доска: удерживайте {abandon} — расторгнуть · [B]/[N] рынок · [R]/[S] ПК", device, ascii),
                "Настройки: [Tab]/[Shift+Tab] вкладка · [Esc] закрыть",
            };
        }

        return new[]
        {
            PromptFormatter.Format("Штурвал: {pitch_up} тангаж/рыскание · {roll_left}/{roll_right} крен", device, ascii),
            thrust,
            modes,
            PromptFormatter.Format("Навигация: {target_next}/{target_prev} цель · {map} карта · {palette} команды", device, ascii),
            PromptFormatter.Format("Полёт: {context} посадка/взлёт/стыковка (контекст) · {pause} меню (удерж.)", device, ascii),
            PromptFormatter.Format("Станция: {move_forward} идти · {look_right} обзор · {sprint} бег · {jump} прыжок/говорить", device, ascii),
            PromptFormatter.Format("Станция: {guide} путеводитель · {pause} меню (удерж.)", device, ascii),
            PromptFormatter.Format("Доска: {pad_v} выбор · {confirm} принять · удерж. {abandon} расторгнуть · {back} закрыть", device, ascii),
            PromptFormatter.Format("Рынок: {confirm} купить · {sell} продать · {back} выйти", device, ascii),
            PromptFormatter.Format("ПК: {tab_prev}/{tab_next} прошивка · {confirm} загрузить · {run} пуск · {stop} стоп · {back} выход", device, ascii),
            PromptFormatter.Format("Гид: {pad_v} выбор · {tab_prev}/{tab_next} колонка · {confirm} читать · {back} назад/выход", device, ascii),
            PromptFormatter.Format("Меню: {pad_v} выбор · {confirm} выбрать · {tab_prev}/{tab_next} вкладка · {back} назад", device, ascii),
        };
    }
}
