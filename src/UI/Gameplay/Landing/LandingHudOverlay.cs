using System;
using DarkSpace.Core.Landing;
using Godot;

namespace DarkSpace.UI.Gameplay.Landing;

/// <summary>
/// Крупный посадочный баннер поверх HUD полёта: стадия («ЗАХОД НА ПОСАДКУ», «ВХОД В АТМОСФЕРУ»,
/// «СНИЖЕНИЕ», «КАСАНИЕ», «НА ПОВЕРХНОСТИ», «ВЗЛЁТ»…), высота/вертикальная скорость, полоса
/// прогресса автопилота, шкала нагрева обшивки и заметная подсказка отмены/выхода/взлёта.
/// </summary>
/// <remarks>
/// Рисуется кодом в логической сетке 640×480 (как HUD хаба) шрифтом <see cref="ThemeDB.FallbackFont"/>,
/// поверх PS1-постобработки не вмешивается, ввод не перехватывает. Все строки приходят из чистого
/// <see cref="LandingPresentation"/>.
/// </remarks>
public partial class LandingHudOverlay : Control
{
    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColOrange = new(1.0f, 0.46f, 0.16f);
    private static readonly Color ColRed = new(1.0f, 0.30f, 0.26f);
    private static readonly Color ColHudText = new(0.80f, 0.88f, 0.95f);
    private static readonly Color ColTextDim = new(0.56f, 0.68f, 0.84f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);

    private LandingHudState? _state;

    /// <summary>Текущее состояние посадочного HUD (или <see langword="null"/> — не рисовать).</summary>
    public LandingHudState? State
    {
        get => _state;
        set => _state = value;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        LandingHudState? state = _state;
        if (state is null || !state.Visible || !Visible)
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

        if (!string.IsNullOrEmpty(state.StormLine))
        {
            // Гроза над площадкой: строка над баннером, красная при риске захода на посадку.
            bool danger = state.StormLine.Contains("РИСКОВАН", StringComparison.Ordinal)
                || state.StormLine.Contains("удар", StringComparison.Ordinal);
            DrawTextCentered(font, 320.0f, 70.0f, state.StormLine, 9, danger ? ColRed : ColAmber);
        }

        if (state.Landed)
        {
            DrawLanded(font, state);
        }
        else
        {
            DrawAutopilot(font, state);
        }
    }

    private void DrawAutopilot(Font font, LandingHudState state)
    {
        const float x = 150.0f;
        const float y = 80.0f;
        const float w = 340.0f;
        const float h = 114.0f;
        bool overheated = state.Heat01 > LandingPresentation.OverheatThreshold;
        Color border = overheated ? ColRed : state.Cancellable ? ColAmber : ColCyan;

        DrawRect(new Rect2(x, y, w, h), new Color(0.012f, 0.02f, 0.045f, 0.72f));
        DrawRect(new Rect2(x, y, w, 1.0f), WithA(border, 0.75f));
        DrawRect(new Rect2(x, y + h - 1.0f, w, 1.0f), WithA(border, 0.45f));
        DrawRect(new Rect2(x, y, 1.0f, h), WithA(border, 0.35f));
        DrawRect(new Rect2(x + w - 1.0f, y, 1.0f, h), WithA(border, 0.35f));

        DrawTextCentered(font, 320.0f, y + 24.0f, state.Title, 15, border.Lerp(Colors.White, 0.25f));
        DrawTextCentered(font, 320.0f, y + 40.0f, state.Subtitle, 9, ColHudText);

        // Полоса прогресса автопилота.
        float barX = x + 26.0f;
        float barW = w - 52.0f;
        float barY = y + 49.0f;
        const float barH = 8.0f;
        DrawRect(new Rect2(barX, barY, barW, barH), new Color(0.10f, 0.14f, 0.22f, 1.0f));
        float fill = barW * Mathf.Clamp((float)state.Progress01, 0.0f, 1.0f);
        DrawRect(new Rect2(barX, barY, fill, barH), state.Cancellable ? ColAmber : ColCyan);
        DrawRect(new Rect2(barX, barY, barW, 1.0f), WithA(ColCyanBright, 0.28f));
        DrawTextCentered(font, 320.0f, barY + barH + 13.0f, LandingFormat.Percent(state.Progress01) + "%", 8, ColCyanBright);

        // Шкала нагрева/перегрева обшивки (ниже процента, без наложения).
        if (!string.IsNullOrEmpty(state.HeatLine))
        {
            float heatY = y + 76.0f;
            DrawRect(new Rect2(barX, heatY, barW, 5.0f), new Color(0.12f, 0.08f, 0.08f, 1.0f));
            float heatFill = barW * Mathf.Clamp((float)state.Heat01, 0.0f, 1.0f);
            DrawRect(new Rect2(barX, heatY, heatFill, 5.0f), overheated ? ColRed : ColOrange);
            DrawTextCentered(font, 320.0f, heatY + 16.0f, state.HeatLine, 8, overheated ? ColRed : ColOrange);
        }

        // Подсказка автопилота / отмены захода.
        Color promptColor = state.Cancellable ? ColAmber : ColTextDim;
        DrawTextCentered(font, 320.0f, y + h - 8.0f, state.PromptLine, 9, promptColor);
    }

    private void DrawLanded(Font font, LandingHudState state)
    {
        const float x = 150.0f;
        const float y = 80.0f;
        const float w = 340.0f;
        const float h = 62.0f;
        DrawRect(new Rect2(x, y, w, h), new Color(0.012f, 0.02f, 0.045f, 0.68f));
        DrawRect(new Rect2(x, y, w, 1.0f), WithA(ColCyan, 0.7f));
        DrawRect(new Rect2(x, y + h - 1.0f, w, 1.0f), WithA(ColCyan, 0.35f));
        DrawTextCentered(font, 320.0f, y + 25.0f, state.Title, 15, ColCyanBright);
        DrawTextCentered(font, 320.0f, y + 45.0f, state.Subtitle, 9, ColHudText);

        // Заметная строка действий у кокпита: выйти из корабля / взлёт.
        const float px = 120.0f;
        const float py = 286.0f;
        const float pw = 400.0f;
        const float ph = 30.0f;
        DrawRect(new Rect2(px, py, pw, ph), new Color(0.012f, 0.02f, 0.045f, 0.78f));
        DrawRect(new Rect2(px, py, pw, 1.0f), WithA(ColAmber, 0.8f));
        DrawRect(new Rect2(px, py + ph - 1.0f, pw, 1.0f), WithA(ColAmber, 0.45f));
        DrawTextCentered(font, 320.0f, py + 20.0f, state.PromptLine, 11, ColAmber.Lerp(Colors.White, 0.25f));
    }

    private void DrawTextCentered(Font font, float centerX, float baseline, string text, int fontSize, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float x = Mathf.Round(centerX - (width * 0.5f));
        DrawString(font, new Vector2(x + 1.0f, baseline + 1.0f), text, HorizontalAlignment.Left, -1.0f, fontSize, new Color(0.0f, 0.0f, 0.0f, 0.9f));
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private static Color WithA(Color color, float alpha) => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}
