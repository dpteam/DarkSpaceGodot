using System;
using System.Globalization;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UI;
using DarkSpace.Core.UniverseMap;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>Точка маркера цели в логических пикселях 640×480.</summary>
/// <param name="X">Координата X.</param>
/// <param name="Y">Координата Y.</param>
/// <param name="OnScreen">Видна ли цель в кадре (иначе — стрелка у края).</param>
public readonly record struct NavMarkerPoint(float X, float Y, bool OnScreen);

/// <summary>
/// Оверлей навигации полёта (PS1, 640×480): компактная строка курса/шага/ETA/риска/угла,
/// подсказка «жми J/X/N», маркер цели и напоминание о месте возврата. Только рисует готовую
/// <see cref="NavigationTelemetry"/>; ввод не перехватывает.
/// </summary>
public partial class NavigationMarkerOverlay : Control
{
    private const float DesignWidth = HudLayoutZones.DesignWidth;
    private const float DesignHeight = HudLayoutZones.DesignHeight;
    private static readonly HudRect PromptZone = HudLayoutZones.BottomCenterPrompt;
    private static readonly HudRect MarkerField = HudLayoutZones.FlightMarkerField;
    private const int BarFontSize = 10;
    private const int SmallFontSize = 9;

    private static readonly Color PanelBg = new(0.012f, 0.018f, 0.034f, 0.9f);
    private static readonly Color TextMain = new(0.93f, 0.97f, 1.0f, 1f);
    private static readonly Color Cyan = new(0.15f, 0.89f, 1.0f, 1f);
    private static readonly Color Amber = new(1.0f, 0.78f, 0.3f, 1f);
    private static readonly Color Green = new(0.45f, 1.0f, 0.72f, 1f);
    private static readonly Color Pink = new(1.0f, 0.55f, 0.85f, 1f);
    private static readonly Color Shadow = new(0.0f, 0.01f, 0.04f, 0.88f);

    /// <summary>Текущая телеметрия сеанса или <see langword="null"/>.</summary>
    public NavigationTelemetry? Telemetry { get; set; }

    /// <summary>Маркер цели или <see langword="null"/>.</summary>
    public NavMarkerPoint? Marker { get; set; }

    /// <summary>Напоминание о месте возврата (когда активного курса нет).</summary>
    public string? ReturnHint { get; set; }

    /// <summary>Время пульсации, секунды.</summary>
    public float PulseTime { get; set; }

    /// <summary>
    /// Уступает ли оверлей главный промпт более приоритетному ведению «СДВГ» (тогда строка и
    /// маркер навигации не рисуются, чтобы не дублировать следующий шаг).
    /// </summary>
    public bool SuppressedByPrimaryPrompt { get; set; }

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

    /// <summary>Передаёт данные кадра оверлею.</summary>
    /// <param name="telemetry">Телеметрия сеанса или <see langword="null"/>.</param>
    /// <param name="marker">Маркер цели или <see langword="null"/>.</param>
    /// <param name="returnHint">Подсказка возврата или <see langword="null"/>.</param>
    /// <param name="pulseTime">Время пульсации.</param>
    public void Present(NavigationTelemetry? telemetry, NavMarkerPoint? marker, string? returnHint, float pulseTime)
    {
        Telemetry = telemetry;
        Marker = marker;
        ReturnHint = string.IsNullOrWhiteSpace(returnHint) ? null : returnHint;
        PulseTime = pulseTime;
        bool show = telemetry is { Active: true } || telemetry is { State: NavigationSessionState.Completed }
            || (telemetry is null && ReturnHint is not null);
        Visible = show && !SuppressedByPrimaryPrompt;
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <summary>Применяет подавление главным промптом и синхронизирует видимость.</summary>
    /// <param name="suppressed">Уступает ли оверлей ведению «СДВГ».</param>
    public void SetPrimarySuppressed(bool suppressed)
    {
        if (SuppressedByPrimaryPrompt == suppressed)
        {
            return;
        }

        SuppressedByPrimaryPrompt = suppressed;
        if (suppressed)
        {
            Visible = false;
        }
        else if (Telemetry is { Active: true } or { State: NavigationSessionState.Completed }
            || (Telemetry is null && ReturnHint is not null))
        {
            Visible = true;
            QueueRedraw();
        }
    }

    /// <summary>Скрывает оверлей и сбрасывает данные.</summary>
    public void Clear()
    {
        Telemetry = null;
        Marker = null;
        ReturnHint = null;
        Visible = false;
    }

    /// <summary>Есть ли активная строка курса/возврат, которой можно владеть в зоне промпта.</summary>
    public bool HasBarContent => Telemetry is { Active: true } or { State: NavigationSessionState.Completed }
        || (Telemetry is null && ReturnHint is not null);

    /// <inheritdoc />
    public override void _Draw()
    {
        if (SuppressedByPrimaryPrompt)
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
        NavigationTelemetry? telemetry = Telemetry;
        if (telemetry is not null)
        {
            if (Marker is { } marker)
            {
                DrawMarker(font, marker, telemetry);
            }

            if (telemetry.Active || telemetry.State == NavigationSessionState.Completed)
            {
                DrawBar(font, telemetry);
            }
        }
        else if (ReturnHint is not null)
        {
            DrawReturnHint(font, ReturnHint);
        }
    }

    private void DrawMarker(Font? font, NavMarkerPoint marker, NavigationTelemetry telemetry)
    {
        float pulse = 0.5f + (0.5f * Mathf.Sin((PulseTime * 4.5f) + 0.7f));
        Color color = telemetry.IsCreative ? Amber : telemetry.NeedsTurn ? new Color(1.0f, 0.55f, 0.35f) : Cyan;
        Vector2 point = new(marker.X, marker.Y);
        Vector2 center = new(DesignWidth * 0.5f, DesignHeight * 0.5f);
        Vector2 delta = point - center;
        float distance = delta.Length();
        Vector2 dir = distance > 1.0e-3f ? delta / distance : Vector2.Down;

        if (distance > 40f)
        {
            Vector2 start = center + (dir * 22f);
            Vector2 end = point - (dir * 12f);
            if (start.DistanceTo(end) > 8f)
            {
                DrawLine(start, end, WithA(color, 0.24f), 1f);
            }
        }

        if (marker.OnScreen)
        {
            float ring = 10f + (1.8f * pulse);
            DrawArc(point, ring, 0f, Mathf.Tau, 18, WithA(color, 0.55f), 1f);
            DrawArc(point, 6f, 0f, Mathf.Tau, 12, WithA(color, 0.94f), 1.6f);
            DrawColoredPolygon(new[] { point + new Vector2(0f, -4f), point + new Vector2(4f, 0f), point + new Vector2(0f, 4f), point + new Vector2(-4f, 0f) }, color);
        }
        else
        {
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 tip = point + (dir * 10f);
            Vector2 left = point - (dir * 4f) + (perp * 6f);
            Vector2 right = point - (dir * 4f) - (perp * 6f);
            DrawColoredPolygon(new[] { tip, left, right }, color);
            DrawArc(point, 12f + (2f * pulse), (float)Math.Atan2(dir.Y, dir.X) - 0.6f, (float)Math.Atan2(dir.Y, dir.X) + 0.6f, 8, WithA(color, 0.65f), 1.4f);
        }

        if (font is null || string.IsNullOrEmpty(telemetry.TargetName))
        {
            return;
        }

        string label = telemetry.TargetName;
        float textWidth = font.GetStringSize(label, HorizontalAlignment.Left, -1.0f, SmallFontSize).X;
        float boxWidth = Mathf.Ceil((textWidth + 12f) * 0.5f) * 2f;
        Vector2 labelCenter = marker.OnScreen
            ? new Vector2(point.X, point.Y - 20f)
            : point - (dir * ((boxWidth * 0.5f) + 30f));
        float x = Mathf.Clamp(Mathf.Round(labelCenter.X - (boxWidth * 0.5f)), 6f, DesignWidth - boxWidth - 6f);
        float y = Mathf.Clamp(Mathf.Round(labelCenter.Y - 9f), MarkerField.Top, MarkerField.Bottom - 16f);
        DrawRect(new Rect2(x, y, boxWidth, 16f), PanelBg);
        DrawRect(new Rect2(x, y, boxWidth, 1f), WithA(color, 0.6f));
        DrawString(font, new Vector2(x + 7f + 1f, y + 12f + 1f), label, HorizontalAlignment.Left, -1f, SmallFontSize, Shadow);
        DrawString(font, new Vector2(x + 7f, y + 12f), label, HorizontalAlignment.Left, -1f, SmallFontSize, color);
    }

    private void DrawBar(Font font, NavigationTelemetry telemetry)
    {
        bool completed = telemetry.State == NavigationSessionState.Completed;
        Color accent = completed ? Green : telemetry.IsCreative ? Amber : Cyan;
        float barX = PromptZone.X;
        float barY = PromptZone.Y;
        float barWidth = PromptZone.Width;
        float barHeight = PromptZone.Height;
        DrawRect(new Rect2(barX, barY, barWidth, barHeight), PanelBg);
        DrawRect(new Rect2(barX, barY, 3f, barHeight), accent);
        DrawRect(new Rect2(barX, barY, barWidth, 1f), WithA(accent, 0.55f));

        float x = barX + 9f;
        float width = barWidth - 18f;
        string title = completed ? "ЦЕЛЬ ДОСТИГНУТА: " + telemetry.TargetName : "КУРС: " + telemetry.TargetName;
        DrawString(font, new Vector2(x + 1f, barY + 11f + 1f), Fit(font, title, width - 70f, BarFontSize), HorizontalAlignment.Left, -1f, BarFontSize, Shadow);
        DrawString(font, new Vector2(x, barY + 11f), Fit(font, title, width - 70f, BarFontSize), HorizontalAlignment.Left, -1f, BarFontSize, accent);
        if (!completed && telemetry.StepCount > 0)
        {
            string stepNumber = (telemetry.CurrentStepIndex + 1).ToString(CultureInfo.InvariantCulture)
                + "/" + telemetry.StepCount.ToString(CultureInfo.InvariantCulture);
            DrawString(font, new Vector2(barX + barWidth - 52f, barY + 11f), stepNumber, HorizontalAlignment.Right, 44f, SmallFontSize, TextMain);
        }

        string info;
        if (completed)
        {
            info = "маршрут завершён · карта Tab";
        }
        else if (telemetry.IsCreative && telemetry.IsInstant)
        {
            info = telemetry.SandboxContract;
        }
        else
        {
            string angle = double.IsNaN(telemetry.AngleDegrees) ? "—" : ((int)Math.Round(telemetry.AngleDegrees)).ToString(CultureInfo.InvariantCulture) + "°";
            info = "ETA " + UniverseMapText.Eta(telemetry.EtaSeconds)
                + " · " + UniverseMapText.Distance(telemetry.DistanceLy)
                + " · риск " + UniverseMapText.Risk(telemetry.Risk)
                + " · угол " + angle;
        }

        DrawString(font, new Vector2(x, barY + 21f), Fit(font, info, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, TextMain);
        DrawString(font, new Vector2(x, barY + 31f), Fit(font, telemetry.Hint, width, BarFontSize), HorizontalAlignment.Left, -1f, BarFontSize, Amber);
    }

    private void DrawReturnHint(Font font, string hint)
    {
        float x = PromptZone.X;
        float y = PromptZone.Y + 8f;
        float width = PromptZone.Width;
        const float height = 18f;
        DrawRect(new Rect2(x, y, width, height), PanelBg);
        DrawRect(new Rect2(x, y, width, 1f), WithA(Pink, 0.6f));
        DrawString(font, new Vector2(x + 7f, y + 13f), Fit(font, hint, width - 14f, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Pink);
    }

    private static string Fit(Font font, string text, float maxWidth, int size)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X <= maxWidth)
        {
            return text;
        }

        int length = text.Length;
        while (length > 0 && font.GetStringSize(text[..length] + "…", HorizontalAlignment.Left, -1f, size).X > maxWidth)
        {
            length--;
        }

        return length <= 0 ? "…" : text[..length] + "…";
    }

    private static Color WithA(Color color, float alpha) => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0f, 1f));
}
