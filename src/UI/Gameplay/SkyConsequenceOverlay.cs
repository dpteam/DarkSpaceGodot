using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Самодостаточный оверлей последствий событий неба: предупреждение (удар, токсины, радиация,
/// помехи, разряд щита) и карточка результата (воронка и находка, обмен, встреча, сигнал).
/// </summary>
/// <remarks>
/// <para>
/// Рисуется кодом шрифтом <see cref="ThemeDB.FallbackFont"/> в собственной безопасной зоне
/// <see cref="HudLayoutZones.SurfaceSkyConsequence"/>; ввод не перехватывает, сцен не создаёт.
/// Это тонкий слой представления: тексты и числа приходят из чистого
/// <c>DarkSpace.Core.SkyEvents.SkyEventConsequences</c> / <c>SkyConsequenceText</c>.
/// </para>
/// <para>
/// Оверлей не меняет мир: он только показывает последствия, которые уже посчитаны ядром.
/// </para>
/// </remarks>
public partial class SkyConsequenceOverlay : Control
{
    private const int MaxDetailLines = 2;

    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColDanger = new(1.0f, 0.42f, 0.32f);
    private static readonly Color ColTextDim = new(0.56f, 0.68f, 0.84f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);

    /// <summary>Показывать ли оверлей (только на поверхности/в посадке).</summary>
    public bool Active { get; set; }

    /// <summary>Строка предупреждения (пустая — предупреждения нет).</summary>
    public string WarnLine { get; set; } = string.Empty;

    /// <summary>Уровень опасности предупреждения 0..3 (цвет и пульсация).</summary>
    public int WarnSeverity { get; set; }

    /// <summary>Сводка эффектов события (видимость, токсины, фон, помехи); пустая — нет эффектов.</summary>
    public IReadOnlyList<string> DetailLines { get; set; } = Array.Empty<string>();

    /// <summary>Строки результатов шага (удар, находка, встреча); пустые — результата нет.</summary>
    public IReadOnlyList<string> ResultLines { get; set; } = Array.Empty<string>();

    /// <summary>Прозрачность карточки результата 0..1 (плавное затухание).</summary>
    public float ResultAlpha { get; set; }

    /// <summary>Фаза пульсации предупреждения, секунды.</summary>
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

        float scale = Mathf.Min(size.X / HudLayoutZones.DesignWidth, size.Y / HudLayoutZones.DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (HudLayoutZones.DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (HudLayoutZones.DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        bool hasWarn = !string.IsNullOrEmpty(WarnLine);
        bool hasResult = ResultLines.Count > 0 && ResultAlpha > 0.02f;
        bool hasDetail = DetailLines.Count > 0 && !hasResult;
        if (!hasWarn && !hasResult && !hasDetail)
        {
            return;
        }

        HudRect zone = HudLayoutZones.SurfaceSkyConsequence;
        float y = zone.Y;
        if (hasWarn)
        {
            DrawWarn(font, zone, y);
            y += 20.0f;
        }

        if (hasResult && y + 20.0f <= zone.Bottom)
        {
            DrawCard(font, zone, y, ResultLines, ResultAlpha, ColAmber);
        }
        else if (hasDetail && y + 20.0f <= zone.Bottom)
        {
            DrawCard(font, zone, y, DetailLines, 1.0f, ColCyanBright);
        }
    }

    private void DrawWarn(Font font, HudRect zone, float y)
    {
        int severity = Math.Clamp(WarnSeverity, 0, 3);
        Color accent = severity >= 2 ? ColDanger : severity == 1 ? ColAmber : ColCyanBright;
        float pulse = severity >= 2
            ? 0.6f + (0.4f * Mathf.Abs(Mathf.Sin(PulseTime * 6.0f)))
            : 1.0f;
        string text = RunUiFormat.FitSingleLine(font, WarnLine, zone.Width - 22.0f, 9);
        float width = Mathf.Min(
            zone.Width,
            Mathf.Ceil((font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, 9).X + 24.0f) * 0.5f) * 2.0f);
        DrawRect(new Rect2(zone.X, y, width, 18.0f), WithA(ColDark, 0.80f));
        DrawRect(new Rect2(zone.X, y, width, 1.0f), WithA(accent, 0.85f * pulse));
        DrawRect(new Rect2(zone.X, y + 17.0f, width, 1.0f), WithA(accent, 0.35f * pulse));
        DrawText(font, zone.X + 7.0f, y + 12.5f, text, 9, WithA(accent, pulse));
    }

    private void DrawCard(
        Font font,
        HudRect zone,
        float y,
        IReadOnlyList<string> lines,
        float alpha,
        Color accent)
    {
        int count = Math.Min(lines.Count, MaxDetailLines);
        if (count <= 0)
        {
            return;
        }

        float height = Mathf.Min(zone.Bottom - y, 9.0f + (count * 12.0f));
        DrawRect(new Rect2(zone.X, y, zone.Width, height), new Color(0.012f, 0.02f, 0.045f, 0.66f * alpha));
        DrawRect(new Rect2(zone.X, y, zone.Width, 1.0f), WithA(accent, 0.55f * alpha));
        for (int i = 0; i < count; i++)
        {
            string line = RunUiFormat.FitSingleLine(font, lines[i], zone.Width - 16.0f, 8);
            DrawText(font, zone.X + 7.0f, y + 11.0f + (i * 12.0f), line, 8, WithA(i == 0 ? accent : ColTextDim, alpha));
        }
    }

    private void DrawText(Font font, float x, float baseline, string text, int fontSize, Color color)
    {
        DrawString(font, new Vector2(x + 1.0f, baseline + 1.0f), text, HorizontalAlignment.Left, -1.0f, fontSize,
            new Color(0.0f, 0.0f, 0.0f, 0.9f * color.A));
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private static Color WithA(Color color, float alpha) => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}