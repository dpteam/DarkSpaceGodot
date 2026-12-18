using System;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Полноэкранный оверлей гиперпрыжка: процедурные полосы скорости, сверхсветовой туннель,
/// FTL-рамка, счётчик дистанции и подсказка пропуска. Рисуется в <see cref="_Draw"/> без
/// текстур и шейдеров, поэтому вписывается в PS1-эстетику и не требует ассетов.
/// </summary>
/// <remarks>
/// <para>
/// Это не загрузочный экран и не отдельная сцена: оверлей живёт в полётном <c>CanvasLayer</c>
/// «Hud» (слой 1) поверх 3D-вида и HUD, пока симуляция продолжает идти. Смена системы при
/// прибытии выполняется на месте (<c>SystemFlightView.SystemTravel</c>), без <c>ChangeScene</c>.
/// </para>
/// <para>
/// Состояние приходит из чистой <see cref="HyperjumpTimeline"/> раз в кадр; здесь нет правил
/// симуляции и случайности: таблица полос создаётся один раз детерминированным PRNG.
/// </para>
/// </remarks>
public partial class HyperjumpOverlay : Control
{
    private const int DesignWidth = 640;
    private const int DesignHeight = 480;
    private const int StreakCount = 72;
    private const int TunnelRingCount = 9;
    private const float MaxFrameDelta = 0.1f;
    private const ulong StreakSeed = 0x48595045UL;
    private const ulong StreakSalt = 0x4A554D50UL;

    private static readonly Color BackdropColor = new(0.004f, 0.008f, 0.020f);
    private static readonly Color StreakColor = new(0.82f, 0.93f, 1.0f);
    private static readonly Color TunnelColor = new(0.34f, 0.62f, 1.0f);
    private static readonly Color CoreColor = new(0.72f, 0.90f, 1.0f);
    private static readonly Color FrameColor = new(0.35f, 0.85f, 1.0f);
    private static readonly Color TextMain = new(0.92f, 0.97f, 1.0f);
    private static readonly Color TextDim = new(0.55f, 0.68f, 0.82f);
    private static readonly Color CreativeColor = new(1.0f, 0.78f, 0.30f);
    private static readonly Color Shadow = new(0.0f, 0.0f, 0.0f, 0.85f);

    private readonly float[] _angles = new float[StreakCount];
    private readonly float[] _offsets = new float[StreakCount];
    private readonly float[] _speeds = new float[StreakCount];
    private readonly float[] _lengths = new float[StreakCount];
    private readonly float[] _brightness = new float[StreakCount];

    private float _time;
    private float _intensity;
    private float _speed;
    private float _flash;
    private float _progress;
    private double _travelledLy;
    private double _totalLy;
    private string _targetName = string.Empty;
    private string _phaseLabel = HyperjumpText.PhaseLabel(HyperjumpPhase.Idle);
    private string _driveLabel = string.Empty;
    private bool _creative;

    /// <summary>Показывается ли оверлей прямо сейчас.</summary>
    public bool IsActive => Visible;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;

        // Детерминированная таблица трасс: одинаковая на всех машинах и запусках.
        var random = new DeterministicRandom(StreakSeed, StreakSalt);
        for (int i = 0; i < StreakCount; i++)
        {
            _angles[i] = random.NextFloat(0.0f, Mathf.Tau);
            _offsets[i] = random.NextFloat(0.0f, 1.0f);
            _speeds[i] = random.NextFloat(0.45f, 1.65f);
            _lengths[i] = random.NextFloat(30.0f, 130.0f);
            _brightness[i] = random.NextFloat(0.45f, 1.0f);
        }
    }

    /// <summary>
    /// Обновляет кадр оверлея из временной шкалы гиперпрыжка и запрашивает перерисовку.
    /// </summary>
    /// <param name="timeline">Активная временная шкала (фазы, прогресс, дистанция).</param>
    /// <param name="targetName">Имя цели/системы прибытия для FTL-рамки.</param>
    /// <param name="driveLabel">Подпись привода, например «ПРИВОД ×2.5».</param>
    /// <param name="creative">Креативный/песочный переход (показывается ярлык мгновенного перехода).</param>
    /// <param name="delta">Длительность кадра, секунды.</param>
    public void Present(
        HyperjumpTimeline timeline,
        string targetName,
        string driveLabel,
        bool creative,
        double delta)
    {
        _time += (float)Math.Clamp(delta, 0.0, MaxFrameDelta);
        _intensity = Mathf.Clamp(timeline.Intensity, 0.0f, 1.0f);
        _speed = Mathf.Clamp(timeline.SpeedFactor, 0.0f, 1.0f);
        _flash = Mathf.Clamp(timeline.Flash, 0.0f, 1.0f);
        _progress = Mathf.Clamp(timeline.Progress, 0.0f, 1.0f);
        _travelledLy = timeline.DistanceTravelledLy;
        _totalLy = timeline.Duration.DistanceLy;
        _targetName = targetName ?? string.Empty;
        _driveLabel = driveLabel ?? string.Empty;
        _creative = creative;
        _phaseLabel = HyperjumpText.PhaseLabel(timeline.Phase);

        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        if (IsInsideTree() && GetParent() is { } parent)
        {
            int last = parent.GetChildCount() - 1;
            if (GetIndex() != last)
            {
                parent.MoveChild(this, last);
            }
        }

        QueueRedraw();
    }

    /// <summary>Скрывает оверлей и перестаёт перехватывать мышь.</summary>
    public void Clear()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        _intensity = 0.0f;
        _speed = 0.0f;
        _flash = 0.0f;
        _creative = false;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_intensity <= 0.001f && _flash <= 0.001f)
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

        var full = new Rect2(0.0f, 0.0f, DesignWidth, DesignHeight);
        var center = new Vector2(DesignWidth * 0.5f, DesignHeight * 0.5f);

        // Глубокий космос: чем сильнее туннель, тем меньше видно обычную сцену под ним.
        DrawRect(full, WithAlpha(BackdropColor, 0.86f * _intensity));
        DrawTunnel(center);
        DrawStreaks(center);
        DrawCore(center);
        DrawFraming();
        DrawReadouts();

        if (_flash > 0.002f)
        {
            DrawRect(full, new Color(0.97f, 0.99f, 1.0f, Mathf.Clamp(_flash * 1.15f, 0.0f, 1.0f)));
        }
    }

    private void DrawStreaks(Vector2 center)
    {
        float activity = (0.25f + (0.75f * _speed)) * _intensity;
        if (activity <= 0.001f)
        {
            return;
        }

        for (int i = 0; i < StreakCount; i++)
        {
            float speed = _speeds[i] * (0.4f + (1.7f * _speed));
            float t = Mathf.PosMod((_time * speed) + _offsets[i], 1.0f);
            float angle = _angles[i];
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float near = 26.0f + (t * t * 430.0f);
            float far = near + (_lengths[i] * (0.35f + (0.65f * t)) * (0.45f + (0.9f * _speed)));
            Vector2 from = center + (direction * near);
            Vector2 to = center + (direction * far);
            float alpha = activity * _brightness[i] * (0.25f + (0.75f * t));

            DrawLine(from, to, WithAlpha(StreakColor, alpha * 0.22f), 3.0f);
            DrawLine(from, to, WithAlpha(StreakColor, alpha * 0.55f), 1.4f);
            DrawLine(from, to, WithAlpha(new Color(0.65f, 0.82f, 1.0f), alpha * 0.35f), 0.8f);
        }
    }

    private void DrawTunnel(Vector2 center)
    {
        if (_intensity <= 0.02f)
        {
            return;
        }

        float spacing = 1.0f / TunnelRingCount;
        for (int i = 0; i < TunnelRingCount; i++)
        {
            float t = Mathf.PosMod((_time * (0.35f + (0.55f * _speed))) + (i * spacing), 1.0f);
            float radius = 14.0f + (t * t * 520.0f);
            float alpha = (1.0f - t) * 0.24f * _intensity;
            DrawArc(center, radius, 0.0f, Mathf.Tau, 48, WithAlpha(TunnelColor, alpha * 0.55f), 2.2f);
            DrawArc(center, radius, _time * 0.9f, (_time * 0.9f) + 2.4f, 20, WithAlpha(CoreColor, alpha), 1.3f);

            // Спиральные сегменты дают ощущение вращения коридора.
            float twist = _time * 0.6f + (i * 0.7f);
            DrawArc(center, radius * 0.92f, twist, twist + 0.9f, 12, WithAlpha(TunnelColor, alpha * 0.7f), 1.0f);
        }
    }

    private void DrawCore(Vector2 center)
    {
        float glow = _intensity * (0.35f + (0.65f * _speed));
        if (glow <= 0.01f)
        {
            return;
        }

        DrawCircle(center, 46.0f, WithAlpha(CoreColor, 0.05f * glow));
        DrawCircle(center, 26.0f, WithAlpha(CoreColor, 0.09f * glow));
        DrawCircle(center, 12.0f, WithAlpha(CoreColor, 0.18f * glow));
        DrawCircle(center, 4.0f + (3.0f * _speed), WithAlpha(Colors.White, 0.55f * glow));
    }

    private void DrawFraming()
    {
        const float margin = 14.0f;
        const float arm = 26.0f;
        float alpha = 0.25f + (0.55f * _intensity);
        Color color = WithAlpha(FrameColor, alpha);

        // Уголки FTL-рамки.
        DrawCorner(new Vector2(margin, margin + arm), new Vector2(margin, margin),
            new Vector2(margin + arm, margin), color);
        DrawCorner(new Vector2(DesignWidth - margin - arm, margin), new Vector2(DesignWidth - margin, margin),
            new Vector2(DesignWidth - margin, margin + arm), color);
        DrawCorner(new Vector2(margin, DesignHeight - margin - arm), new Vector2(margin, DesignHeight - margin),
            new Vector2(margin + arm, DesignHeight - margin), color);
        DrawCorner(new Vector2(DesignWidth - margin - arm, DesignHeight - margin),
            new Vector2(DesignWidth - margin, DesignHeight - margin),
            new Vector2(DesignWidth - margin, DesignHeight - margin - arm), color);

        // Боковые шкалы скорости.
        for (int i = 0; i <= 12; i++)
        {
            float y = 120.0f + (i * 20.0f);
            float length = (i % 3 == 0) ? 9.0f : 5.0f;
            DrawLine(new Vector2(margin + 4.0f, y), new Vector2(margin + 4.0f + length, y), color, 1.0f);
            DrawLine(new Vector2(DesignWidth - margin - 4.0f - length, y),
                new Vector2(DesignWidth - margin - 4.0f, y), color, 1.0f);
        }
    }

    private void DrawReadouts()
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        // Верхняя строка: FTL слева, фаза по центру, привод справа.
        DrawString(font, new Vector2(22.0f, 30.0f), "FTL", HorizontalAlignment.Left, -1.0f, 16, Shadow);
        DrawString(font, new Vector2(20.0f, 28.0f), "FTL", HorizontalAlignment.Left, -1.0f, 16, FrameColor);
        DrawCentered(font, 27.0f, "ГИПЕРПРЫЖОК", 12, TextMain);

        if (!string.IsNullOrEmpty(_targetName))
        {
            DrawCentered(font, 44.0f, Fit(font, _targetName, 360.0f, 10), 10, TextDim);
        }

        if (!string.IsNullOrEmpty(_driveLabel))
        {
            float width = font.GetStringSize(_driveLabel, HorizontalAlignment.Left, -1.0f, 10).X;
            DrawString(font, new Vector2(DesignWidth - 22.0f - width, 28.0f), _driveLabel,
                HorizontalAlignment.Left, -1.0f, 10, WithAlpha(FrameColor, 0.9f));
        }

        if (_creative)
        {
            const string badge = "КРЕАТИВ · МГНОВЕННЫЙ ПЕРЕХОД";
            float width = font.GetStringSize(badge, HorizontalAlignment.Left, -1.0f, 9).X;
            float x = (DesignWidth - width) * 0.5f;
            DrawRect(new Rect2(x - 8.0f, 52.0f, width + 16.0f, 16.0f), WithAlpha(CreativeColor, 0.14f));
            DrawRect(new Rect2(x - 8.0f, 52.0f, width + 16.0f, 1.0f), WithAlpha(CreativeColor, 0.7f));
            DrawString(font, new Vector2(x, 64.0f), badge, HorizontalAlignment.Left, -1.0f, 9, CreativeColor);
        }

        // Фаза и прогресс коридора.
        DrawCentered(font, 96.0f, _phaseLabel, 11, FrameColor);
        const float barWidth = 300.0f;
        float barX = (DesignWidth - barWidth) * 0.5f;
        DrawRect(new Rect2(barX, 104.0f, barWidth, 12.0f), WithAlpha(new Color(0.02f, 0.05f, 0.10f), 0.8f));
        DrawRect(new Rect2(barX, 104.0f, barWidth, 1.0f), WithAlpha(FrameColor, 0.45f));
        DrawRect(new Rect2(barX, 115.0f, barWidth, 1.0f), WithAlpha(FrameColor, 0.45f));
        DrawRect(new Rect2(barX + 1.0f, 106.0f, (barWidth - 2.0f) * _progress, 8.0f),
            WithAlpha(FrameColor, 0.30f));
        DrawRect(new Rect2(barX + 1.0f, 108.0f, (barWidth - 2.0f) * _progress, 4.0f),
            WithAlpha(CoreColor, 0.55f));
        float cursorX = barX + 1.0f + ((barWidth - 2.0f) * _progress);
        DrawRect(new Rect2(cursorX - 1.0f, 103.0f, 2.0f, 14.0f), Colors.White);

        // Нижний блок: счётчик дистанции.
        const float panelWidth = 320.0f;
        float panelX = (DesignWidth - panelWidth) * 0.5f;
        DrawRect(new Rect2(panelX, 396.0f, panelWidth, 40.0f), WithAlpha(new Color(0.01f, 0.03f, 0.06f), 0.72f));
        DrawRect(new Rect2(panelX, 396.0f, panelWidth, 1.0f), WithAlpha(FrameColor, 0.55f));
        DrawRect(new Rect2(panelX, 435.0f, panelWidth, 1.0f), WithAlpha(FrameColor, 0.35f));
        DrawCentered(font, 411.0f, "ДИСТАНЦИЯ", 8, TextDim);
        DrawCentered(font, 429.0f, HyperjumpText.Counter(_travelledLy, _totalLy), 13, TextMain);

        float progressPercent = _progress * 100.0f;
        string percent = progressPercent.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%";
        DrawString(font, new Vector2(panelX + panelWidth - 42.0f, 411.0f), percent,
            HorizontalAlignment.Left, -1.0f, 9, WithAlpha(FrameColor, 0.9f));

        // Подсказка пропуска: единственный интерактивный элемент кадра.
        DrawCentered(font, 460.0f, "ESC / SPACE / ENTER — ПРОПУСТИТЬ", 9, TextDim);
        DrawCentered(font, 472.0f, "СИСТЕМА СМЕНИТСЯ НА ВЫХОДЕ — БЕЗ ЗАГРУЗОЧНОГО ЭКРАНА", 8,
            WithAlpha(TextDim, 0.65f));
    }

    private void DrawCentered(Font font, float baselineY, string text, int size, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, size).X;
        float x = (DesignWidth - width) * 0.5f;
        DrawString(font, new Vector2(x + 1.0f, baselineY + 1.0f), text, HorizontalAlignment.Left, -1.0f, size, Shadow);
        DrawString(font, new Vector2(x, baselineY), text, HorizontalAlignment.Left, -1.0f, size, color);
    }

    private static string Fit(Font font, string text, float maxWidth, int size)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0.0f)
        {
            return string.Empty;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, size).X <= maxWidth)
        {
            return text;
        }

        int length = text.Length;
        while (length > 0
            && font.GetStringSize(text[..length] + "…", HorizontalAlignment.Left, -1.0f, size).X > maxWidth)
        {
            length--;
        }

        return length <= 0 ? string.Empty : text[..length] + "…";
    }

    private static Color WithAlpha(Color color, float alpha)
        => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));

    private void DrawCorner(Vector2 from, Vector2 corner, Vector2 to, Color color)
    {
        DrawLine(from, corner, color, 1.5f);
        DrawLine(corner, to, color, 1.5f);
    }
}