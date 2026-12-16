using System.Collections.Generic;
using Godot;

namespace DarkSpace.UI.Gameplay.Landing;

/// <summary>
/// HUD прогулки по поверхности планеты (640×480, PS1): название планеты/координаты/гравитация/
/// температура/высота/скорость, таймер смены, счётчик находок, прицел, контекстный промпт
/// взаимодействия («[E] — Сесть в корабль»), всплывающее уведомление о находке и подсказка управления.
/// </summary>
/// <remarks>
/// Рисуется кодом шрифтом <see cref="ThemeDB.FallbackFont"/>, ввод не перехватывает. Строки
/// форматируются чистым <see cref="DarkSpace.Core.Surface.SurfaceHudFormatter"/>.
/// </remarks>
public partial class SurfaceHudOverlay : Control
{
    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColHudText = new(0.80f, 0.88f, 0.95f);
    private static readonly Color ColTextDim = new(0.56f, 0.68f, 0.84f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);

    /// <summary>Активен ли HUD прогулки (в кокпите/полёте скрыт).</summary>
    public bool Active { get; set; }

    /// <summary>Строка состояния поверхности (планета, координаты, гравитация, температура, высота, скорость).</summary>
    public string StatusLine { get; set; } = string.Empty;

    /// <summary>Строка смены/находок в правом верхнем углу.</summary>
    public string ShiftLine { get; set; } = string.Empty;

    /// <summary>Строка находок в правом верхнем углу.</summary>
    public string CollectedLine { get; set; } = string.Empty;

    /// <summary>Контекстный промпт взаимодействия (с глифом клавиши) или пустая строка.</summary>
    public string PromptLine { get; set; } = string.Empty;

    /// <summary>Текст всплывающего уведомления (находка/осмотр).</summary>
    public string Toast { get; set; } = string.Empty;

    /// <summary>Прозрачность уведомления 0..1.</summary>
    public float ToastAlpha { get; set; }

    /// <summary>Нижняя подсказка управления.</summary>
    public string HintLine { get; set; } = string.Empty;

    /// <summary>Фаза пульсации прицела/промпта (секунды).</summary>
    public float PulseTime { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!Active)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            return;
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawStatus(font);
        DrawTopRight(font);
        DrawCrosshair(font);
        DrawPrompt(font);
        DrawToast(font);
        DrawHint(font);
    }

    private void DrawStatus(Font font)
    {
        if (string.IsNullOrEmpty(StatusLine))
        {
            return;
        }

        string[] lines = StatusLine.Split('\n');
        float width = 0.0f;
        for (int i = 0; i < lines.Length; i++)
        {
            float lineWidth = font.GetStringSize(lines[i], HorizontalAlignment.Left, -1.0f, i == 0 ? 11 : 8).X;
            width = Mathf.Max(width, lineWidth);
        }

        float boxW = Mathf.Ceil((width + 20.0f) * 0.5f) * 2.0f;
        DrawRect(new Rect2(8.0f, 10.0f, boxW, 52.0f), new Color(0.012f, 0.02f, 0.045f, 0.62f));
        DrawRect(new Rect2(8.0f, 10.0f, boxW, 1.0f), WithA(ColCyan, 0.45f));
        for (int i = 0; i < lines.Length; i++)
        {
            int fontSize = i == 0 ? 11 : 8;
            Color color = i == 0 ? ColCyanBright : ColHudText;
            DrawText(font, 16.0f, 26.0f + (i * 13.0f), lines[i], fontSize, color);
        }
    }

    private void DrawTopRight(Font font)
    {
        if (!string.IsNullOrEmpty(ShiftLine))
        {
            DrawTextRight(font, 630.0f, 23.0f, ShiftLine, 9, ColAmber);
        }

        if (!string.IsNullOrEmpty(CollectedLine))
        {
            DrawTextRight(font, 630.0f, 37.0f, CollectedLine, 9, ColCyanBright);
        }
    }

    private void DrawCrosshair(Font font)
    {
        float pulse = 0.72f + (0.28f * Mathf.Sin(PulseTime * 4.0f));
        Color color = WithA(ColCyanBright, 0.55f + (0.25f * pulse));
        DrawRect(new Rect2(317.0f, 239.0f, 6.0f, 1.0f), color);
        DrawRect(new Rect2(319.5f, 236.5f, 1.0f, 6.0f), color);
    }

    private void DrawPrompt(Font font)
    {
        if (string.IsNullOrEmpty(PromptLine))
        {
            return;
        }

        const int fontSize = 11;
        float textWidth = font.GetStringSize(PromptLine, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float boxW = Mathf.Ceil((textWidth + 34.0f) * 0.5f) * 2.0f;
        float x = Mathf.Round((640.0f - boxW) * 0.5f);
        const float y = 326.0f;
        const float h = 30.0f;
        float pulse = 0.7f + (0.3f * Mathf.Sin(PulseTime * 5.0f));
        DrawRect(new Rect2(x, y, boxW, h), new Color(0.012f, 0.02f, 0.045f, 0.78f));
        DrawRect(new Rect2(x, y, boxW, 1.0f), WithA(ColAmber, 0.85f * pulse));
        DrawRect(new Rect2(x, y + h - 1.0f, boxW, 1.0f), WithA(ColAmber, 0.4f * pulse));
        DrawTextCentered(font, 320.0f, y + 20.0f, PromptLine, fontSize, ColAmber.Lerp(Colors.White, 0.25f));
    }

    private void DrawToast(Font font)
    {
        if (string.IsNullOrEmpty(Toast) || ToastAlpha <= 0.02f)
        {
            return;
        }

        const int fontSize = 9;
        const float maxWidth = 430.0f;
        List<string> lines = WrapText(font, Toast, fontSize, maxWidth);
        float height = 12.0f + (lines.Count * 12.0f);
        const float y = 246.0f;
        Color border = WithA(ColCyan, 0.55f * ToastAlpha);
        DrawRect(new Rect2(88.0f, y, 464.0f, height), new Color(0.012f, 0.02f, 0.045f, 0.72f * ToastAlpha));
        DrawRect(new Rect2(88.0f, y, 464.0f, 1.0f), border);
        DrawRect(new Rect2(88.0f, y + height - 1.0f, 464.0f, 1.0f), WithA(ColCyan, 0.28f * ToastAlpha));
        Color color = WithA(ColHudText, ToastAlpha);
        for (int i = 0; i < lines.Count; i++)
        {
            DrawTextCentered(font, 320.0f, y + 15.0f + (i * 12.0f), lines[i], fontSize, color);
        }
    }

    private void DrawHint(Font font)
    {
        if (string.IsNullOrEmpty(HintLine))
        {
            return;
        }

        DrawTextCentered(font, 320.0f, 468.0f, HintLine, 8, WithA(ColTextDim, 0.92f));
    }

    private static List<string> WrapText(Font font, string text, int fontSize, float maxWidth)
    {
        var lines = new List<string>();
        string[] words = text.Split(' ');
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string candidate = current.Length == 0 ? words[i] : current + " " + words[i];
            if (current.Length > 0 && font.GetStringSize(candidate, HorizontalAlignment.Left, -1.0f, fontSize).X > maxWidth)
            {
                lines.Add(current);
                current = words[i];
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    private void DrawText(Font font, float x, float baseline, string text, int fontSize, Color color)
    {
        DrawString(font, new Vector2(x + 1.0f, baseline + 1.0f), text, HorizontalAlignment.Left, -1.0f, fontSize, new Color(0.0f, 0.0f, 0.0f, 0.9f * color.A));
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private void DrawTextCentered(Font font, float centerX, float baseline, string text, int fontSize, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float x = Mathf.Round(centerX - (width * 0.5f));
        DrawText(font, x, baseline, text, fontSize, color);
    }

    private void DrawTextRight(Font font, float rightX, float baseline, string text, int fontSize, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        DrawText(font, Mathf.Round(rightX - width), baseline, text, fontSize, color);
    }

    private static Color WithA(Color color, float alpha) => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}
