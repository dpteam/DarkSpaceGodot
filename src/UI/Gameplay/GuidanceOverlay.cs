using System;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Оверлей режима «СДВГ» (PS1, 640×480): 3D-маркер цели/стрелка у края экрана и нижняя строка
/// «Следующий шаг: …». Используется и в полёте, и в хабе станции.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей только рисует готовое <see cref="GuidanceState"/> и рассчитанный
/// <see cref="GuidanceMarker"/>: выбор шага и проекция живут в чистом ядре
/// (<see cref="FlightGuidance"/>, <see cref="HubGuidance"/>, <see cref="GuidanceProjection"/>).
/// Ввод не перехватывается. Вызывающий вид кладёт оверлей первым ребёнком HUD-слоя, чтобы
/// штатные панели/подписи/диалоги всегда рисовались поверх и не перекрывались.
/// </para>
/// </remarks>
public partial class GuidanceOverlay : Control
{
    private const float DesignWidth = 640.0f;
    private const float DesignHeight = 480.0f;
    private const float BarHeight = 22.0f;
    private const float BarPadX = 12.0f;
    private const float BarIconWidth = 16.0f;
    private const int BarFontSize = 11;
    private const int LabelFontSize = 10;
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.88f);
    private static readonly Color LabelBg = new(0.012f, 0.017f, 0.032f, 0.74f);
    private static readonly Color TextMain = new(0.92f, 0.96f, 1.0f);
    private static readonly Color Cyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color Amber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color Shadow = new(0.0f, 0.01f, 0.04f, 0.86f);

    /// <summary>Готовое состояние ведения (или <see langword="null"/>).</summary>
    public GuidanceState? State { get; set; }

    /// <summary>Рассчитанный маркер цели в логических пикселях 640×480.</summary>
    public GuidanceMarker? Marker { get; set; }

    /// <summary>Время пульсации, секунды.</summary>
    public float PulseTime { get; set; }

    /// <summary>
    /// Верхняя координата нижней строки шага в логической сетке 640×480. По умолчанию строка
    /// центрируется в зоне <see cref="HudLayoutZones.BottomCenterPrompt"/> (y=300..334).
    /// </summary>
    public float BarY { get; set; } = 306.0f;

    /// <summary>Максимальная ширина нижней строки шага (не шире зоны главного промпта).</summary>
    public float BarMaxWidth { get; set; } = HudLayoutZones.BottomCenterPrompt.Width;

    /// <summary>Основной акцент (рамка строки, кольцо маркера).</summary>
    public Color AccentColor { get; set; } = Amber;

    /// <summary>Цвет маркера/стрелки цели.</summary>
    public Color MarkerColor { get; set; } = Cyan;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <summary>Передаёт данные кадра для отрисовки.</summary>
    /// <param name="state">Состояние ведения или <see langword="null"/>.</param>
    /// <param name="marker">Маркер цели в логических 640×480 или <see langword="null"/>.</param>
    /// <param name="pulseTime">Время пульсации, секунды.</param>
    public void Present(GuidanceState? state, GuidanceMarker? marker, float pulseTime)
    {
        State = state;
        Marker = marker;
        PulseTime = pulseTime;
        bool show = state is { Visible: true } && (!string.IsNullOrEmpty(state.BarText) || marker.HasValue);
        Visible = show;
        if (show)
        {
            QueueRedraw();
        }
    }

    /// <summary>Скрывает оверлей и сбрасывает данные.</summary>
    public void Clear()
    {
        State = null;
        Marker = null;
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        GuidanceState? state = State;
        if (state is null || !state.Visible)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        float scale = Mathf.Min(size.X / DesignWidth, size.Y / DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        Font? font = ThemeDB.FallbackFont;
        if (Marker is { } marker)
        {
            DrawMarker(font, state, marker);
        }

        if (font is not null && !string.IsNullOrEmpty(state.BarText))
        {
            DrawStepBar(font, state);
        }
    }

    private void DrawMarker(Font? font, GuidanceState state, GuidanceMarker marker)
    {
        float pulse = 0.5f + (0.5f * Mathf.Sin((PulseTime * 4.5f) + 0.7f));
        Color color = MarkerColor.Lerp(Colors.White, state.HighlightInteractable ? 0.35f * pulse : 0.08f * pulse);
        Vector2 point = new((float)marker.X, (float)marker.Y);
        Vector2 center = new(DesignWidth * 0.5f, DesignHeight * 0.5f);
        Vector2 toMarker = point - center;
        float distance = toMarker.Length();
        Vector2 dir = distance > 1.0e-3f ? toMarker / distance : Vector2.Down;

        // Тонкая линия ведения от прицела к маркеру (не перекрывает сам прицел).
        if (distance > 46.0f)
        {
            Vector2 lineStart = center + (dir * 22.0f);
            Vector2 lineEnd = point - (dir * (marker.OnScreen ? 12.0f : 14.0f));
            if (lineStart.DistanceTo(lineEnd) > 8.0f)
            {
                DrawLine(lineStart, lineEnd, WithA(color, 0.26f), 1.0f);
            }
        }

        if (marker.OnScreen)
        {
            float ring = state.HighlightInteractable ? 12.0f + (2.0f * pulse) : 9.0f + (1.5f * pulse);
            DrawArc(point, ring, 0.0f, Mathf.Tau, 18, WithA(color, 0.55f), 1.0f);
            DrawArc(point, 6.0f, 0.0f, Mathf.Tau, 12, WithA(color, 0.90f), 1.5f);
            DrawColoredPolygon(new[] { point + new Vector2(0.0f, -4.0f), point + new Vector2(4.0f, 0.0f), point + new Vector2(0.0f, 4.0f), point + new Vector2(-4.0f, 0.0f) }, color);
        }
        else
        {
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 tip = point + (dir * 10.0f);
            Vector2 left = point - (dir * 4.0f) + (perp * 6.0f);
            Vector2 right = point - (dir * 4.0f) - (perp * 6.0f);
            DrawColoredPolygon(new[] { tip, left, right }, color);
            DrawLine(point - (dir * 4.0f), point + (dir * 4.0f), WithA(color, 0.45f), 1.0f);
            float startAngle = (float)marker.AngleRadians - 0.6f;
            DrawArc(point, 12.0f + (2.0f * pulse), startAngle, startAngle + 1.2f, 8, WithA(color, 0.65f), 1.5f);
        }

        if (font is null || string.IsNullOrEmpty(state.MarkerLabel))
        {
            return;
        }

        string label = state.MarkerLabel;
        float textWidth = font.GetStringSize(label, HorizontalAlignment.Left, -1.0f, LabelFontSize).X;
        float boxWidth = Mathf.Ceil((textWidth + 12.0f) * 0.5f) * 2.0f;
        Vector2 labelCenter;
        if (marker.OnScreen)
        {
            labelCenter = new Vector2(point.X, point.Y - 20.0f);
            if (labelCenter.Y < 16.0f)
            {
                labelCenter.Y = point.Y + 24.0f;
            }
        }
        else
        {
            // Стрелка у края должна оставаться видимой: подпись отступает внутрь на свою полуширину и зазор.
            labelCenter = point - (dir * ((boxWidth * 0.5f) + 34.0f));
        }

        HudRect field = HudLayoutZones.FlightMarkerField;
        float x = Mathf.Clamp(Mathf.Round(labelCenter.X - (boxWidth * 0.5f)), 6.0f, DesignWidth - boxWidth - 6.0f);
        float y = Mathf.Clamp(Mathf.Round(labelCenter.Y - 9.0f), field.Top, field.Bottom - 16.0f);
        DrawRect(new Rect2(x, y, boxWidth, 16.0f), LabelBg);
        DrawRect(new Rect2(x, y, boxWidth, 1.0f), WithA(color, 0.45f));
        DrawString(font, new Vector2(x + 7.0f + 1.0f, y + 12.0f + 1.0f), label, HorizontalAlignment.Left, -1.0f, LabelFontSize, Shadow);
        DrawString(font, new Vector2(x + 7.0f, y + 12.0f), label, HorizontalAlignment.Left, -1.0f, LabelFontSize, color);
    }

    private void DrawStepBar(Font font, GuidanceState state)
    {
        float pulse = 0.72f + (0.28f * Mathf.Sin(PulseTime * 4.5f));
        Color accent = state.HighlightInteractable ? AccentColor.Lerp(Colors.White, 0.25f * pulse) : AccentColor;
        HudRect promptZone = HudLayoutZones.BottomCenterPrompt;
        float maxWidth = Mathf.Min(BarMaxWidth, promptZone.Width);
        float available = Mathf.Max(120.0f, maxWidth - (BarPadX * 2.0f) - BarIconWidth);
        string text = RunUiFormat.FitSingleLine(font, state.BarText, available, BarFontSize);
        float textWidth = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, BarFontSize).X;
        float boxWidth = Mathf.Min(maxWidth, Mathf.Ceil((textWidth + BarIconWidth + (BarPadX * 2.0f)) * 0.5f) * 2.0f);
        float x = Mathf.Round(promptZone.CenterX - (boxWidth * 0.5f));
        float y = Mathf.Clamp(BarY, promptZone.Top, promptZone.Bottom - BarHeight);

        DrawRect(new Rect2(x, y, boxWidth, BarHeight), PanelBg);
        DrawRect(new Rect2(x, y, boxWidth, 1.5f), WithA(accent, 0.88f * pulse));
        DrawRect(new Rect2(x, y + BarHeight - 1.5f, boxWidth, 1.5f), WithA(accent, 0.40f));
        DrawRect(new Rect2(x, y, 3.0f, BarHeight), WithA(accent, 0.95f));

        Vector2 iconCenter = new(x + BarPadX + 4.0f, y + (BarHeight * 0.5f));
        float r = 4.0f + (1.0f * pulse);
        DrawColoredPolygon(
            new[]
            {
                iconCenter + new Vector2(0.0f, -r),
                iconCenter + new Vector2(r, 0.0f),
                iconCenter + new Vector2(0.0f, r),
                iconCenter + new Vector2(-r, 0.0f),
            },
            accent);

        Vector2 textPos = new(x + BarPadX + BarIconWidth, y + 15.0f);
        DrawString(font, textPos + new Vector2(1.0f, 1.0f), text, HorizontalAlignment.Left, -1.0f, BarFontSize, Shadow);
        DrawString(font, textPos, text, HorizontalAlignment.Left, -1.0f, BarFontSize, state.HighlightInteractable ? accent.Lerp(TextMain, 0.5f) : TextMain);
    }

    private static Color WithA(Color color, float alpha) => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}
