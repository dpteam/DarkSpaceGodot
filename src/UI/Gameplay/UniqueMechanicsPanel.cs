using System;
using DarkSpace.Core.Unique;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Самодраная PS1-панель (640×480) для Phase 1 срезов необычных механик: слингшот, эхо-локация,
/// торговая интуиция.
/// </summary>
/// <remarks>
/// <para>
/// Панель только рисует <see cref="UniquePanelModel"/>, собранную ядром: никаких правил, состояния мира
/// и случайности здесь нет. Это presentation-оверлей бесшовного мира — он не создаёт сцен, не делает
/// загрузочных экранов, телепортов и подмены уровней; его показывает существующее представление
/// (кокпит/хаб/поверхность) поверх текущего кадра.
/// </para>
/// <para>
/// Рисунок полностью процедурный: рамка, скан-линии, шкала, сетка эха, гипербола пролёта и график цены.
/// Никаких внешних текстур и шрифтов, кроме <see cref="ThemeDB.FallbackFont"/>.
/// </para>
/// </remarks>
public partial class UniqueMechanicsPanel : Control
{
    /// <summary>Ширина макета панели в «дизайнерских» пикселях.</summary>
    public const float DesignWidth = 640.0f;

    /// <summary>Высота макета панели в «дизайнерских» пикселях.</summary>
    public const float DesignHeight = 480.0f;

    private const float PanelLeft = 18.0f;
    private const float PanelTop = 14.0f;
    private const float PanelRight = 622.0f;
    private const float PanelBottom = 466.0f;
    private const float HeaderHeight = 46.0f;
    private const float StatsLeft = 34.0f;
    private const float StatsTop = 76.0f;
    private const float StatsWidth = 268.0f;
    private const float StatsRowHeight = 22.0f;
    private const float VisualLeft = 322.0f;
    private const float VisualTop = 76.0f;
    private const float VisualWidth = 282.0f;
    private const float VisualHeight = 232.0f;
    private const float GaugeTop = 322.0f;
    private const float GaugeHeight = 14.0f;
    private const float NotesTop = 366.0f;
    private const float FooterTop = 444.0f;

    private static readonly Color PanelBackTop = new(0.035f, 0.058f, 0.075f, 0.96f);
    private static readonly Color PanelBackBottom = new(0.012f, 0.022f, 0.034f, 0.98f);
    private static readonly Color FrameMain = new(0.52f, 0.78f, 0.64f, 0.95f);
    private static readonly Color FrameDim = new(0.18f, 0.32f, 0.28f, 0.9f);
    private static readonly Color TextMain = new(0.90f, 0.98f, 0.92f, 1.0f);
    private static readonly Color TextDim = new(0.52f, 0.66f, 0.60f, 1.0f);
    private static readonly Color Scanline = new(0.62f, 0.92f, 0.74f, 0.055f);
    private static readonly Color Good = new(0.62f, 1.0f, 0.52f, 1.0f);
    private static readonly Color Warn = new(1.0f, 0.80f, 0.32f, 1.0f);
    private static readonly Color Bad = new(1.0f, 0.38f, 0.34f, 1.0f);
    private static readonly Color[] TileColors =
    {
        new(0.16f, 0.22f, 0.24f, 1.0f), // порода
        new(0.30f, 0.86f, 0.92f, 1.0f), // полость
        new(1.0f, 0.76f, 0.30f, 1.0f),  // металл
        new(0.72f, 0.42f, 0.86f, 1.0f), // пустота/шум
    };

    private UniquePanelModel? _model;
    private Vector2 _viewport = new(DesignWidth, DesignHeight);

    /// <summary>Есть ли модель для отрисовки.</summary>
    public bool HasModel => _model is not null;

    /// <summary>Вид механики последней показанной модели (или <see langword="null"/>).</summary>
    public UniqueMechanicKind? CurrentKind => _model?.Kind;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <summary>Показывает панель по модели ядра (модель нормализуется копией).</summary>
    /// <param name="model">Модель панели.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public void Present(UniquePanelModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model.Clamped();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Скрывает панель и очищает модель.</summary>
    public void Clear()
    {
        _model = null;
        Visible = false;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        UniquePanelModel? model = _model;
        if (model is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = _viewport;
        }

        _viewport = size;
        float scale = Mathf.Min(size.X / DesignWidth, size.Y / DesignHeight);
        if (scale <= 0.0f)
        {
            scale = 1.0f;
        }

        Vector2 origin = new(
            (size.X - (DesignWidth * scale)) * 0.5f,
            (size.Y - (DesignHeight * scale)) * 0.5f);

        DrawBackdrop(origin, scale);
        DrawFrame(origin, scale, ToneColor(model.Tone));
        DrawHeader(font, model, origin, scale, ToneColor(model.Tone));
        DrawStats(font, model, origin, scale);
        DrawVisual(font, model, origin, scale, ToneColor(model.Tone));
        DrawGauge(font, model, origin, scale, ToneColor(model.Tone));
        DrawNotes(font, model, origin, scale);
    }

    private void DrawBackdrop(Vector2 origin, float scale)
    {
        var full = new Rect2(
            origin.X + (PanelLeft * scale),
            origin.Y + (PanelTop * scale),
            (PanelRight - PanelLeft) * scale,
            (PanelBottom - PanelTop) * scale);
        DrawRect(full, PanelBackBottom);
        var topHalf = new Rect2(full.Position, new Vector2(full.Size.X, full.Size.Y * 0.55f));
        DrawRect(topHalf, PanelBackTop);

        // Скан-линии PS1: тонкие горизонтальные полосы через каждые 3 «дизайнерских» пикселя.
        // Ограничиваем число полос, чтобы крошечный вьюпорт не съел кадр.
        float step = Mathf.Max(3.0f * scale, full.Size.Y / 160.0f);
        float y = full.Position.Y + step;
        while (y < full.End.Y)
        {
            DrawLine(new Vector2(full.Position.X, y), new Vector2(full.End.X, y), Scanline, 1.0f);
            y += step;
        }
    }

    private void DrawFrame(Vector2 origin, float scale, Color tone)
    {
        Rect2 outer = D(origin, scale, PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop);
        Rect2 inner = D(origin, scale, PanelLeft + 4.0f, PanelTop + 4.0f,
            PanelRight - PanelLeft - 8.0f, PanelBottom - PanelTop - 8.0f);
        DrawRect(outer, FrameDim, false, 2.0f);
        DrawRect(inner, FrameMain, false, 1.0f);

        // Уголки-засечки — дешёвый «приборный» акцент.
        float tick = 14.0f * scale;
        DrawLine(outer.Position, outer.Position + new Vector2(tick, 0f), tone, 2.0f);
        DrawLine(outer.Position, outer.Position + new Vector2(0f, tick), tone, 2.0f);
        DrawLine(new Vector2(outer.End.X, outer.Position.Y),
            new Vector2(outer.End.X - tick, outer.Position.Y), tone, 2.0f);
        DrawLine(new Vector2(outer.Position.X, outer.End.Y),
            new Vector2(outer.Position.X + tick, outer.End.Y), tone, 2.0f);
    }

    private void DrawHeader(Font font, UniquePanelModel model, Vector2 origin, float scale, Color tone)
    {
        DrawRect(D(origin, scale, PanelLeft + 8.0f, PanelTop + 8.0f,
            PanelRight - PanelLeft - 16.0f, HeaderHeight), new Color(0.02f, 0.05f, 0.045f, 0.92f));
        DrawLine(
            D(origin, scale, PanelLeft + 8.0f, PanelTop + 8.0f + HeaderHeight),
            D(origin, scale, PanelRight - 8.0f, PanelTop + 8.0f + HeaderHeight),
            tone,
            1.0f);
        DrawText(font, origin, scale, PanelLeft + 18.0f, PanelTop + 30.0f, model.Title, 16, tone);
        DrawText(font, origin, scale, PanelLeft + 18.0f, PanelTop + 46.0f, model.Subtitle, 9, TextDim);
    }

    private void DrawStats(Font font, UniquePanelModel model, Vector2 origin, float scale)
    {
        for (int i = 0; i < model.Stats.Count; i++)
        {
            UniquePanelStat stat = model.Stats[i];
            float y = StatsTop + (i * StatsRowHeight);
            if (y > StatsTop + (StatsRowHeight * 8.0f))
            {
                break;
            }

            DrawText(font, origin, scale, StatsLeft, y, stat.Label, 9, TextDim);
            DrawText(font, origin, scale, StatsLeft + 130.0f, y, stat.Value, 10,
                stat.Highlight ? TextMain : TextDim);
            DrawLine(
                D(origin, scale, StatsLeft, y + 5.0f),
                D(origin, scale, StatsLeft + StatsWidth, y + 5.0f),
                new Color(0.20f, 0.30f, 0.28f, 0.35f),
                1.0f);
        }
    }

    private void DrawVisual(Font font, UniquePanelModel model, Vector2 origin, float scale, Color tone)
    {
        Rect2 frame = D(origin, scale, VisualLeft - 6.0f, VisualTop - 8.0f,
            VisualWidth + 12.0f, VisualHeight + 16.0f);
        DrawRect(frame, new Color(0.012f, 0.028f, 0.024f, 0.9f));
        DrawRect(frame, FrameDim, false, 1.0f);
        DrawCrossGrid(origin, scale, tone);

        switch (model.Visual)
        {
            case UniquePanelVisual.SlingshotArc:
                DrawSlingshotPath(origin, scale, model, tone);
                break;
            case UniquePanelVisual.EchoGrid:
                DrawEchoGrid(origin, scale, model);
                break;
            case UniquePanelVisual.TradeChart:
                DrawTradeChart(origin, scale, model, tone);
                break;
            default:
                DrawText(font, origin, scale, VisualLeft + 8.0f, VisualTop + 20.0f, "НЕТ ДАННЫХ", 10, TextDim);
                break;
        }
    }

    private void DrawCrossGrid(Vector2 origin, float scale, Color tone)
    {
        Color grid = new(tone.R * 0.35f, tone.G * 0.35f, tone.B * 0.35f, 0.35f);
        for (int i = 1; i < 4; i++)
        {
            float x = VisualLeft + (VisualWidth * i / 4.0f);
            float y = VisualTop + (VisualHeight * i / 4.0f);
            DrawLine(D(origin, scale, x, VisualTop), D(origin, scale, x, VisualTop + VisualHeight), grid, 1.0f);
            DrawLine(D(origin, scale, VisualLeft, y), D(origin, scale, VisualLeft + VisualWidth, y), grid, 1.0f);
        }
    }

    private void DrawSlingshotPath(Vector2 origin, float scale, UniquePanelModel model, Color tone)
    {
        if (model.Path.Count < 2)
        {
            return;
        }

        var points = new Vector2[model.Path.Count];
        for (int i = 0; i < model.Path.Count; i++)
        {
            points[i] = VisualPoint(origin, scale, model.Path[i]);
        }

        DrawPolyline(points, tone, 2.0f, true);
        Vector2 focus = VisualPoint(origin, scale, model.Focus);
        DrawCircle(focus, 4.0f * scale, new Color(0.86f, 0.92f, 0.72f, 1.0f));
        DrawArc(focus, 7.0f * scale, 0.0f, Mathf.Tau, 14, FrameDim, 1.0f);
        DrawCircle(points[0], 2.5f * scale, TextMain);
        DrawCircle(points[^1], 3.0f * scale, tone);
        DrawTextLine(ThemeDB.FallbackFont, origin, scale, VisualLeft + 4.0f, VisualTop + VisualHeight + 12.0f,
            "ГИПЕРБОЛА ПРОЛЁТА · ТЕЛО В ФОКУСЕ", 8, TextDim);
    }

    private void DrawEchoGrid(Vector2 origin, float scale, UniquePanelModel model)
    {
        if (model.GridWidth <= 0 || model.GridHeight <= 0 || model.GridCells.Length == 0)
        {
            return;
        }

        float cell = Mathf.Min(VisualWidth / model.GridWidth, VisualHeight / model.GridHeight);
        float gridWidth = cell * model.GridWidth;
        float gridHeight = cell * model.GridHeight;
        float left = VisualLeft + ((VisualWidth - gridWidth) * 0.5f);
        float top = VisualTop + ((VisualHeight - gridHeight) * 0.5f);

        for (int y = 0; y < model.GridHeight; y++)
        {
            for (int x = 0; x < model.GridWidth; x++)
            {
                int index = (y * model.GridWidth) + x;
                bool revealed = index < model.GridRevealed.Length && model.GridRevealed[index];
                byte tile = index < model.GridCells.Length ? model.GridCells[index] : (byte)0;
                int palette = tile > 3 ? 0 : tile;
                var rect = new Rect2(
                    origin.X + ((left + (x * cell)) * scale),
                    origin.Y + ((top + (y * cell)) * scale),
                    cell * scale,
                    cell * scale);
                if (revealed)
                {
                    Color fill = TileColors[palette];
                    DrawRect(rect.Grow(-0.5f * scale), new Color(fill.R, fill.G, fill.B, 0.78f));
                    DrawRect(rect, new Color(fill.R, fill.G, fill.B, 0.95f), false, 1.0f);
                    if (palette == 1)
                    {
                        DrawArc(rect.GetCenter(), (cell * scale * 0.28f), 0.0f, Mathf.Tau, 8, TextMain, 1.0f);
                    }
                }
                else
                {
                    DrawRect(rect.Grow(-0.5f * scale), new Color(0.03f, 0.07f, 0.06f, 0.85f));
                    DrawRect(rect, new Color(0.12f, 0.20f, 0.18f, 0.55f), false, 1.0f);
                    DrawCircle(rect.GetCenter(), Mathf.Max(0.6f, 0.7f * scale), new Color(0.2f, 0.3f, 0.28f, 0.8f));
                }
            }
        }
    }

    private void DrawTradeChart(Vector2 origin, float scale, UniquePanelModel model, Color tone)
    {
        if (model.Series.Length < 2)
        {
            return;
        }

        float midY = VisualTop + VisualHeight - ((float)model.SeriesMid * VisualHeight);
        DrawLine(
            D(origin, scale, VisualLeft, midY),
            D(origin, scale, VisualLeft + VisualWidth, midY),
            new Color(0.55f, 0.62f, 0.45f, 0.55f),
            1.0f);

        var points = new Vector2[model.Series.Length];
        for (int i = 0; i < model.Series.Length; i++)
        {
            float x = VisualLeft + (VisualWidth * i / (model.Series.Length - 1.0f));
            float y = VisualTop + VisualHeight - (float)model.Series[i] * VisualHeight;
            points[i] = D(origin, scale, x, y);
        }

        for (int i = 0; i < points.Length - 1; i++)
        {
            DrawLine(points[i], points[i + 1], tone, 2.0f);
            DrawRect(new Rect2(points[i], new Vector2(points[i + 1].X - points[i].X, 1.0f)),
                new Color(tone.R, tone.G, tone.B, 0.10f));
        }

        DrawCircle(points[0], 2.5f * scale, TextMain);
        DrawCircle(points[^1], 3.0f * scale, tone);
        DrawTextLine(ThemeDB.FallbackFont, origin, scale, VisualLeft + 4.0f, VisualTop + VisualHeight + 12.0f,
            "ЦЕНА · СТАРТ / ГОРИЗОНТ", 8, TextDim);
    }

    private void DrawGauge(Font font, UniquePanelModel model, Vector2 origin, float scale, Color tone)
    {
        DrawText(font, origin, scale, StatsLeft, GaugeTop - 7.0f, model.GaugeLabel, 8, TextDim);
        Rect2 back = D(origin, scale, StatsLeft, GaugeTop, PanelRight - StatsLeft - 22.0f, GaugeHeight);
        DrawRect(back, new Color(0.02f, 0.05f, 0.045f, 0.95f));
        DrawRect(back, FrameDim, false, 1.0f);

        float fraction = Mathf.Clamp((float)model.GaugeFraction, 0.0f, 1.0f);
        var fill = new Rect2(back.Position, new Vector2(back.Size.X * fraction, back.Size.Y));
        DrawRect(fill, new Color(tone.R, tone.G, tone.B, 0.55f));
        for (int i = 1; i < 10; i++)
        {
            float x = back.Position.X + (back.Size.X * i / 10.0f);
            DrawLine(new Vector2(x, back.Position.Y), new Vector2(x, back.End.Y),
                new Color(0f, 0f, 0f, 0.35f), 1.0f);
        }

        DrawText(font, origin, scale, PanelRight - 74.0f, GaugeTop + 11.0f,
            UniqueFormat.Percent1(fraction * 100.0), 9, TextMain);
    }

    private void DrawNotes(Font font, UniquePanelModel model, Vector2 origin, float scale)
    {
        for (int i = 0; i < model.Notes.Count && i < 3; i++)
        {
            DrawText(font, origin, scale, StatsLeft, NotesTop + (i * 14.0f), model.Notes[i], 8, TextDim);
        }

        DrawLine(
            D(origin, scale, StatsLeft, FooterTop - 8.0f),
            D(origin, scale, PanelRight - 22.0f, FooterTop - 8.0f),
            FrameDim,
            1.0f);
        DrawText(font, origin, scale, StatsLeft, FooterTop + 6.0f, model.Footer, 8, FrameMain);
    }

    private Vector2 VisualPoint(Vector2 origin, float scale, UniquePanelPoint point)
    {
        float x = VisualLeft + ((float)point.X * VisualWidth);
        float y = VisualTop + ((float)point.Y * VisualHeight);
        return D(origin, scale, x, y);
    }

    private void DrawText(
        Font font,
        Vector2 origin,
        float scale,
        float x,
        float y,
        string text,
        int fontSize,
        Color color)
    {
        DrawTextLine(font, origin, scale, x, y, text, fontSize, color);
    }

    private void DrawTextLine(
        Font font,
        Vector2 origin,
        float scale,
        float x,
        float y,
        string text,
        int fontSize,
        Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Vector2 position = D(origin, scale, x, y);
        DrawString(
            font,
            position,
            text,
            HorizontalAlignment.Left,
            -1.0f,
            Mathf.Max(7, Mathf.RoundToInt(fontSize * Mathf.Max(0.75f, scale))),
            color);
    }

    private static Vector2 D(Vector2 origin, float scale, float x, float y)
        => new(origin.X + (x * scale), origin.Y + (y * scale));

    private static Rect2 D(Vector2 origin, float scale, float x, float y, float width, float height)
        => new(origin.X + (x * scale), origin.Y + (y * scale), width * scale, height * scale);

    private static Color ToneColor(UniquePanelTone tone) => tone switch
    {
        UniquePanelTone.Good => Good,
        UniquePanelTone.Warn => Warn,
        UniquePanelTone.Bad => Bad,
        _ => FrameMain,
    };
}
