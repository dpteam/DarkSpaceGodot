using System;
using System.Collections.Generic;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-оверлей прогулки внутри корабля (640×480): заголовок борта и отсека, верхняя подсказка
/// управления, контекстный промпт «[E] …», всплывающее уведомление, информационная панель
/// (терминал трюма, инженерный пульт, койка, ящик, отказ шлюза) и затемнение короткого отдыха.
/// </summary>
/// <remarks>
/// Рисуется кодом без внешних ассетов; ввод не перехватывает (<see cref="Control.MouseFilter"/> =
/// <c>Ignore</c>), все параметры выставляет <c>SystemFlightView.Interior</c>. Шрифт —
/// <see cref="ThemeDB.FallbackFont"/>; поверх работает <c>Ps1Overlay</c>.
/// </remarks>
public partial class ShipInteriorOverlay : Control
{
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColOrange = new(1.0f, 0.60f, 0.24f);
    private static readonly Color ColHudText = new(0.74f, 0.82f, 0.90f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);
    private static readonly Color ColPanel = new(0.012f, 0.02f, 0.045f, 0.94f);

    /// <summary>Видим ли оверлей (совпадает с открытой прогулкой).</summary>
    public bool Active { get; set; }

    /// <summary>Заголовок борта в левом верхнем углу.</summary>
    public string Caption { get; set; } = string.Empty;

    /// <summary>Название текущего отсека в правом верхнем углу.</summary>
    public string RoomTitle { get; set; } = string.Empty;

    /// <summary>Текст верхней подсказки управления.</summary>
    public string HintText { get; set; } = string.Empty;

    /// <summary>Подпись промпта без клавиши.</summary>
    public string PromptText { get; set; } = string.Empty;

    /// <summary>Глиф клавиши взаимодействия.</summary>
    public string PromptKey { get; set; } = "E";

    /// <summary>Прозрачность промпта 0..1.</summary>
    public float PromptAlpha { get; set; }

    /// <summary>Текст всплывающего уведомления.</summary>
    public string ToastText { get; set; } = string.Empty;

    /// <summary>Прозрачность уведомления 0..1.</summary>
    public float ToastAlpha { get; set; }

    /// <summary>Открыта ли информационная панель.</summary>
    public bool PanelOpen { get; set; }

    /// <summary>Заголовок панели.</summary>
    public string PanelTitle { get; set; } = string.Empty;

    /// <summary>Видимые строки панели (уже с учётом прокрутки).</summary>
    public IReadOnlyList<string> PanelLines { get; set; } = Array.Empty<string>();

    /// <summary>Подсказка управления панелью.</summary>
    public string PanelHint { get; set; } = string.Empty;

    /// <summary>Текущая прокрутка (для индикатора).</summary>
    public int PanelScroll { get; set; }

    /// <summary>Максимальная прокрутка (0 — нечего прокручивать).</summary>
    public int PanelMaxScroll { get; set; }

    /// <summary>Полная прозрачность панели 0..1 (для плавного появления).</summary>
    public float PanelAlpha { get; set; } = 1f;

    /// <summary>Время анимации (пульсация рамки промпта).</summary>
    public float PulseTime { get; set; }

    /// <summary>Прозрачность затемнения отдыха 0..1.</summary>
    public float OverlayAlpha { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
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
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(Vector2.Zero, 0.0f, Vector2.One);
        if (offset.X > 0.0f || offset.Y > 0.0f || offset.X + (640.0f * scale) < size.X || offset.Y + (480.0f * scale) < size.Y)
        {
            DrawRect(new Rect2(0.0f, 0.0f, size.X, size.Y), ColDark);
        }

        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        Font? font = ThemeDB.FallbackFont;
        if (font != null)
        {
            DrawHeader(font);
            DrawTopHint(font);
            DrawPrompt(font);
            DrawToast(font);
        }

        // Затемнение отдыха на койке ложится на мир и HUD, но не на саму панель — её текст остаётся читаемым.
        if (OverlayAlpha > 0.004f)
        {
            DrawRect(new Rect2(0.0f, 0.0f, 640.0f, 480.0f), new Color(0.004f, 0.006f, 0.016f, Mathf.Clamp(OverlayAlpha, 0.0f, 1.0f)));
        }

        if (PanelOpen)
        {
            DrawPanel(font);
        }
    }

    private void DrawHeader(Font font)
    {
        if (!string.IsNullOrEmpty(Caption))
        {
            DrawText(font, new Vector2(12.0f, 23.0f), Caption, 12, ColCyanBright, shadow: true);
        }

        if (!string.IsNullOrEmpty(RoomTitle))
        {
            DrawTextRight(font, 628.0f, 23.0f, RoomTitle, 10, ColAmber, shadow: true);
        }
    }

    private void DrawTopHint(Font font)
    {
        if (string.IsNullOrEmpty(HintText))
        {
            return;
        }

        float textWidth = font.GetStringSize(HintText, HorizontalAlignment.Left, -1.0f, 9).X;
        float barWidth = Mathf.Ceil((textWidth + 26.0f) * 0.5f) * 2.0f;
        float x = Mathf.Round((640.0f - barWidth) * 0.5f);
        DrawRect(new Rect2(x, 32.0f, barWidth, 20.0f), new Color(0.012f, 0.02f, 0.045f, 0.74f));
        DrawRect(new Rect2(x, 32.0f, barWidth, 1.0f), new Color(0.15f, 0.89f, 1.0f, 0.32f));
        DrawRect(new Rect2(x, 51.0f, barWidth, 1.0f), new Color(0.15f, 0.89f, 1.0f, 0.20f));
        DrawTextCentered(font, 320.0f, 46.0f, HintText, 9, ColHudText, shadow: true);
    }

    private void DrawPrompt(Font font)
    {
        float alpha = PromptAlpha;
        if (alpha <= 0.01f || string.IsNullOrEmpty(PromptText) || PanelOpen)
        {
            return;
        }

        string key = string.IsNullOrEmpty(PromptKey) ? "E" : PromptKey;
        const int fontSize = 13;
        float labelWidth = font.GetStringSize(PromptText, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float keyBox = Mathf.Max(26.0f, font.GetStringSize(key, HorizontalAlignment.Left, -1.0f, 14).X + 12.0f);
        float boxWidth = Mathf.Ceil((16.0f + keyBox + 10.0f + labelWidth + 16.0f) * 0.5f) * 2.0f;
        float x = Mathf.Round((640.0f - boxWidth) * 0.5f);
        float y = 404.0f;
        float pulse = 0.72f + (0.28f * Mathf.Sin(PulseTime * 5.0f));

        DrawRect(new Rect2(x, y, boxWidth, 36.0f), new Color(0.012f, 0.02f, 0.045f, 0.90f * alpha));
        DrawRect(new Rect2(x, y, boxWidth, 2.0f), WithA(ColAmber, 0.85f * alpha * pulse));
        DrawRect(new Rect2(x, y + 34.0f, boxWidth, 2.0f), WithA(new Color(0.15f, 0.89f, 1.0f), 0.45f * alpha));

        float kx = x + 12.0f;
        float ky = y + 7.0f;
        DrawRect(new Rect2(kx, ky, keyBox, 22.0f), WithA(ColAmber, 0.92f * alpha));
        DrawRect(new Rect2(kx + 2.0f, ky + 2.0f, keyBox - 4.0f, 18.0f), WithA(new Color(0.08f, 0.06f, 0.03f), alpha));
        DrawTextCentered(font, kx + (keyBox * 0.5f), ky + 17.0f, key, 14, WithA(ColAmber, alpha));

        float tx = kx + keyBox + 10.0f;
        DrawText(font, new Vector2(tx, y + 23.0f), PromptText, fontSize, WithA(ColCyanBright, alpha), shadow: true);
    }

    private void DrawToast(Font font)
    {
        float alpha = ToastAlpha;
        if (alpha <= 0.01f || string.IsNullOrEmpty(ToastText))
        {
            return;
        }

        float textWidth = font.GetStringSize(ToastText, HorizontalAlignment.Left, -1.0f, 11).X;
        float boxWidth = Mathf.Min(600.0f, Mathf.Ceil((textWidth + 32.0f) * 0.5f) * 2.0f);
        float x = Mathf.Round((640.0f - boxWidth) * 0.5f);
        float y = 364.0f;
        DrawRect(new Rect2(x, y, boxWidth, 26.0f), new Color(0.02f, 0.025f, 0.05f, 0.9f * alpha));
        DrawRect(new Rect2(x, y, boxWidth, 2.0f), WithA(ColOrange, 0.8f * alpha));
        DrawRect(new Rect2(x, y + 24.0f, boxWidth, 2.0f), WithA(ColAmber, 0.35f * alpha));
        string shown = FitLine(font, ToastText, boxWidth - 24.0f, 11);
        DrawTextCentered(font, 320.0f, y + 18.0f, shown, 11, WithA(ColCyanBright, alpha), shadow: true);
    }

    private void DrawPanel(Font? font)
    {
        float alpha = Mathf.Clamp(PanelAlpha, 0.0f, 1.0f);
        if (alpha <= 0.01f)
        {
            return;
        }

        DrawRect(new Rect2(0.0f, 0.0f, 640.0f, 480.0f), new Color(0.0f, 0.0f, 0.0f, 0.58f * alpha));
        const float panelX = 76.0f;
        const float panelY = 64.0f;
        const float panelW = 488.0f;
        const float panelH = 352.0f;
        DrawRect(new Rect2(panelX, panelY, panelW, panelH), WithA(ColPanel, alpha));
        DrawRect(new Rect2(panelX, panelY, panelW, 2.0f), WithA(ColAmber, 0.85f * alpha));
        DrawRect(new Rect2(panelX, panelY + panelH - 2.0f, panelW, 2.0f), WithA(new Color(0.15f, 0.89f, 1.0f), 0.45f * alpha));
        DrawRect(new Rect2(panelX, panelY, 2.0f, panelH), WithA(new Color(0.15f, 0.89f, 1.0f), 0.35f * alpha));
        DrawRect(new Rect2(panelX + panelW - 2.0f, panelY, 2.0f, panelH), WithA(new Color(0.15f, 0.89f, 1.0f), 0.35f * alpha));

        if (font == null)
        {
            return;
        }

        DrawText(font, new Vector2(panelX + 18.0f, panelY + 28.0f), PanelTitle, 13, WithA(ColCyanBright, alpha), shadow: true);
        DrawRect(new Rect2(panelX + 18.0f, panelY + 38.0f, panelW - 36.0f, 1.0f), WithA(new Color(0.15f, 0.89f, 1.0f), 0.30f * alpha));

        float lineY = panelY + 62.0f;
        const float lineHeight = 19.0f;
        for (int i = 0; i < PanelLines.Count; i++)
        {
            string line = PanelLines[i];
            if (!string.IsNullOrEmpty(line))
            {
                int colorMode = i % 5;
                Color color = i == 0
                    ? ColAmber
                    : colorMode == 0 ? ColCyanBright : ColHudText;
                DrawText(font, new Vector2(panelX + 20.0f, lineY), FitLine(font, line, panelW - 56.0f, 11), 11, WithA(color, alpha), shadow: true);
            }

            lineY += lineHeight;
        }

        if (PanelMaxScroll > 0)
        {
            float trackX = panelX + panelW - 16.0f;
            float trackY = panelY + 54.0f;
            float trackH = 220.0f;
            DrawRect(new Rect2(trackX, trackY, 4.0f, trackH), new Color(0.10f, 0.14f, 0.22f, 0.9f * alpha));
            int total = PanelMaxScroll + Math.Max(1, PanelLines.Count);
            float thumbH = Mathf.Max(18.0f, trackH * (Mathf.Max(1, PanelLines.Count) / (float)Math.Max(1, PanelLines.Count + PanelMaxScroll)));
            float thumbY = trackY + ((trackH - thumbH) * (PanelScroll / (float)Math.Max(1, PanelMaxScroll)));
            DrawRect(new Rect2(trackX, thumbY, 4.0f, thumbH), WithA(ColAmber, 0.9f * alpha));
        }

        if (!string.IsNullOrEmpty(PanelHint))
        {
            DrawTextCentered(font, 320.0f, panelY + panelH - 16.0f, PanelHint, 10, WithA(ColHudText, alpha), shadow: true);
        }
    }

    private static string FitLine(Font font, string text, float maxWidth, int fontSize)
    {
        if (string.IsNullOrEmpty(text) || font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "…";
        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            string candidate = text[..mid].TrimEnd() + ellipsis;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1.0f, fontSize).X <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low <= 0 ? ellipsis : text[..low].TrimEnd() + ellipsis;
    }

    private void DrawText(Font font, Vector2 position, string text, int fontSize, Color color, bool shadow = false)
    {
        if (shadow)
        {
            DrawString(
                font,
                position + new Vector2(1.0f, 1.0f),
                text,
                HorizontalAlignment.Left,
                -1.0f,
                fontSize,
                new Color(0.0f, 0.01f, 0.04f, color.A * 0.85f));
        }

        DrawString(font, position, text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private void DrawTextCentered(Font font, float centerX, float baseline, string text, int fontSize, Color color, bool shadow = false)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        DrawText(font, new Vector2(Mathf.Round(centerX - (width * 0.5f)), baseline), text, fontSize, color, shadow);
    }

    private void DrawTextRight(Font font, float rightX, float baseline, string text, int fontSize, Color color, bool shadow = false)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        DrawText(font, new Vector2(Mathf.Round(rightX - width), baseline), text, fontSize, color, shadow);
    }

    private static Color WithA(Color c, float alpha) => new(c.R, c.G, c.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}
