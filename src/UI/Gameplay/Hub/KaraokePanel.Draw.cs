using System;
using System.Globalization;
using DarkSpace.Core.Karaoke;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

public partial class KaraokePanel
{
    private static readonly Color ColGreen = new(0.49f, 0.99f, 0.0f);
    private static readonly Color ColCyan = new(0.0f, 0.9f, 0.9f);
    private static readonly Color ColText = new(0.86f, 0.91f, 0.96f);
    private static readonly Color ColDim = new(0.5f, 0.6f, 0.75f);
    private static readonly Color ColYellow = new(1.0f, 0.82f, 0.28f);
    private static readonly Color ColRed = new(1.0f, 0.32f, 0.28f);
    private static readonly Color ColPink = new(1.0f, 0.38f, 0.78f);
    private static readonly Color ColAmber = new(1.0f, 0.72f, 0.3f);
    private static readonly Color ColOrange = new(1.0f, 0.55f, 0.28f);
    private static readonly Color ColPanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color ColContentBg = new(0.018f, 0.028f, 0.048f, 0.95f);
    private static readonly Color ColChoiceBg = new(0.02f, 0.03f, 0.05f, 0.86f);
    private static readonly Color ColHighlight = new(0.16f, 0.08f, 0.16f, 0.94f);
    private static readonly Color ColDimBorder = new(0.32f, 0.22f, 0.38f, 0.85f);
    private static readonly Color ColBackdrop = new(0.0f, 0.0f, 0.0f, 0.72f);
    private static readonly Color ColInkDark = new(0.05f, 0.04f, 0.08f, 0.95f);

    private static readonly Color[] LaneColors =
    {
        new(1.0f, 0.38f, 0.78f),
        new(0.0f, 0.9f, 0.9f),
        new(1.0f, 0.72f, 0.3f),
        new(0.49f, 0.99f, 0.0f),
    };

    private const float PanelX = 14f;
    private const float PanelY = 8f;
    private const float PanelW = 612f;
    private const float PanelH = 464f;
    private const float FooterDividerY = 427f;
    private const float FooterLine1Y = 443f;
    private const float FooterLine2Y = 459f;

    private const float MenuRowX = 26f;
    private const float MenuRowY = 88f;
    private const float MenuRowW = 350f;
    private const float MenuRowH = 49f;
    private const float MenuRowStep = 55f;
    private const float StartButtonY = 366f;
    private const float StartButtonH = 36f;
    private const float ResultButtonY = 372f;
    private const float ResultButtonH = 34f;

    private const float HighwayX = 160f;
    private const float HighwayTop = 190f;
    private const float HighwayHitY = 384f;
    private const float HighwayLaneW = 80f;
    private const float ApproachMs = 1700f;

    private static Rect2 SongRowRect(int index) => new(MenuRowX, MenuRowY + (index * MenuRowStep), MenuRowW, MenuRowH);

    private static Rect2 StartButtonRect() => new(MenuRowX, StartButtonY, 588f, StartButtonH);

    private static Rect2 RetryButtonRect() => new(26f, ResultButtonY, 286f, ResultButtonH);

    private static Rect2 BackButtonRect() => new(328f, ResultButtonY, 286f, ResultButtonH);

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

        _clickTargets.Clear();
        DrawRect(new Rect2(Vector2.Zero, size), ColBackdrop);
        DrawPanelFrame(font);
        switch (_mode)
        {
            case KaraokePanelMode.Menu:
                DrawMenu(font);
                break;
            case KaraokePanelMode.Playing:
                DrawPlaying(font);
                break;
            default:
                DrawResults(font);
                break;
        }

        DrawFooter(font);
    }

    // ------------------------------------------------------------------ Каркас

    private void DrawPanelFrame(Font font)
    {
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, ColPanelBg);
        DrawRect(panel, ColPink, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            Alpha(ColCyan, 0.4f),
            false,
            1f);

        for (float y = PanelY + 6f; y < PanelY + PanelH - 4f; y += 4f)
        {
            DrawLine(
                new Vector2(PanelX + 4f, y),
                new Vector2(PanelX + PanelW - 4f, y),
                new Color(0f, 0f, 0f, 0.10f),
                1f);
        }

        DrawString(font, new Vector2(28f, 31f), "ХИТЫ СМЕНЫ · КАРАОКЕ-АВТОМАТ", HorizontalAlignment.Left, -1f, 16, ColAmber);
        string seedLabel = "PS1-ДЖУКБОКС · СИД 0x" + (_worldSeed & 0xFFFFFFFFUL).ToString("X8", CultureInfo.InvariantCulture);
        DrawTextRight(font, 612f, 30f, seedLabel, 10, ColCyan);
        DrawLine(new Vector2(26f, 40f), new Vector2(614f, 40f), ColDimBorder, 1f);
    }

    private void DrawFooter(Font font)
    {
        DrawLine(new Vector2(26f, FooterDividerY), new Vector2(614f, FooterDividerY), ColDimBorder, 1f);
        string line1;
        string line2;
        switch (_mode)
        {
            case KaraokePanelMode.Menu:
                line1 = "↑↓ / WASD / мышь — выбрать песню · Enter / Space — петь · 1–5 — сразу запустить · Esc — выход";
                line2 = "Геймпад: D-pad / стик — выбор · A — петь · B — выход";
                break;
            case KaraokePanelMode.Playing:
                line1 = "В ТАКТ: Space / Enter / A / клик ЛКМ · геймпад A · Esc / B — прервать номер";
                line2 = "Лови ноты на полосе: ИДЕАЛЬНО ±" + KaraokeRules.PerfectWindowMs.ToString(CultureInfo.InvariantCulture)
                    + " мс · ОТЛИЧНО ±" + KaraokeRules.GreatWindowMs.ToString(CultureInfo.InvariantCulture)
                    + " мс · НОРМАЛЬНО ±" + KaraokeRules.GoodWindowMs.ToString(CultureInfo.InvariantCulture) + " мс";
                break;
            default:
                line1 = "Enter / Space / A — спеть ещё раз · Esc / B — к выбору песни · клик по кнопкам";
                line2 = "Геймпад: A — ещё раз · B — к выбору · Записи живут только в этой сессии хаба";
                break;
        }

        DrawString(font, new Vector2(28f, FooterLine1Y), line1, HorizontalAlignment.Left, 588f, 9, ColText);
        DrawString(font, new Vector2(28f, FooterLine2Y), line2, HorizontalAlignment.Left, 588f, 9, ColDim);
    }

    // ------------------------------------------------------------------ Меню выбора песни

    private void DrawMenu(Font font)
    {
        for (int i = 0; i < KaraokeCatalog.SongCount; i++)
        {
            KaraokeSongDefinition song = KaraokeCatalog.Get(i);
            Rect2 rect = SongRowRect(i);
            int target = AddClickTarget(rect, ClickAction.SelectSong, i);
            bool selected = i == _selectedSong;
            bool hover = target == _hoverIndex;
            Color accent = Rgb(song.ColorRgb);

            DrawRect(rect, selected ? ColHighlight : ColChoiceBg);
            DrawRect(rect, selected ? accent : (hover ? ColCyan : Alpha(ColDimBorder, 0.8f)), false, selected ? 2f : 1f);
            DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 5f, rect.Size.Y), selected ? accent : Alpha(accent, 0.55f));

            string number = (i + 1).ToString(CultureInfo.InvariantCulture);
            DrawString(font, new Vector2(rect.Position.X + 14f, rect.Position.Y + 22f), number, HorizontalAlignment.Left, -1f, 12, selected ? accent : ColDim);

            string title = StationHubUiTheme.FitSingleLine(font, song.Title, MenuRowW - 92f, 12);
            DrawString(font, new Vector2(rect.Position.X + 34f, rect.Position.Y + 21f), title, HorizontalAlignment.Left, -1f, 12, selected ? Colors.White : ColText);

            string performer = StationHubUiTheme.FitSingleLine(font, song.Performer, MenuRowW - 92f, 9);
            DrawString(font, new Vector2(rect.Position.X + 34f, rect.Position.Y + 38f), performer, HorizontalAlignment.Left, -1f, 9, selected ? ColAmber : ColDim);

            string bpm = song.Bpm.ToString(CultureInfo.InvariantCulture) + " BPM";
            DrawTextRight(font, rect.Position.X + rect.Size.X - 10f, rect.Position.Y + 20f, bpm, 9, selected ? ColCyan : ColDim);

            int best = _records.BestScore(i);
            string bestLabel = best > 0 ? "РЕКОРД " + best.ToString(CultureInfo.InvariantCulture) : "—";
            DrawTextRight(font, rect.Position.X + rect.Size.X - 10f, rect.Position.Y + 38f, bestLabel, 8, best > 0 ? ColYellow : ColDim);

            if (selected)
            {
                float blink = 0.55f + (0.45f * MathF.Sin((float)_visualTime * 6f));
                DrawString(font, new Vector2(rect.Position.X + rect.Size.X - 16f, rect.Position.Y + 29f), "▶", HorizontalAlignment.Left, -1f, 11, Alpha(Colors.White, blink));
            }
        }

        DrawMenuPoster(font);

        Rect2 startRect = StartButtonRect();
        int startTarget = AddClickTarget(startRect, ClickAction.Start, 0);
        bool startHover = startTarget == _hoverIndex;
        DrawRect(startRect, startHover ? ColHighlight : new Color(0.09f, 0.05f, 0.1f, 0.94f));
        DrawRect(startRect, startHover ? ColYellow : ColPink, false, 2f);
        float pulse = 0.75f + (0.25f * MathF.Sin((float)_visualTime * 4f));
        DrawString(
            font,
            new Vector2(startRect.Position.X, startRect.Position.Y + 24f),
            "▶  ПЕТЬ!  [Enter / Space / A]  —  НАЧАТЬ НОМЕР",
            HorizontalAlignment.Center,
            startRect.Size.X,
            12,
            Alpha(startHover ? ColYellow : ColAmber, pulse));
    }

    private void DrawMenuPoster(Font font)
    {
        KaraokeSongDefinition song = KaraokeCatalog.Get(_selectedSong);
        Color accent = Rgb(song.ColorRgb);
        var rect = new Rect2(388f, 88f, 226f, 278f);
        DrawRect(rect, ColContentBg);
        DrawRect(rect, Alpha(accent, 0.85f), false, 1.5f);
        DrawString(font, new Vector2(rect.Position.X + 12f, rect.Position.Y + 21f), "АФИША СМЕНЫ", HorizontalAlignment.Left, -1f, 10, accent);
        DrawLine(new Vector2(rect.Position.X + 12f, rect.Position.Y + 28f), new Vector2(rect.Position.X + rect.Size.X - 12f, rect.Position.Y + 28f), Alpha(accent, 0.5f), 1f);

        string title = StationHubUiTheme.FitMultiline(font, song.Title, rect.Size.X - 24f, 14, 2, out _);
        DrawMultilineString(
            font,
            new Vector2(rect.Position.X + 12f, rect.Position.Y + 48f),
            title,
            HorizontalAlignment.Left,
            rect.Size.X - 24f,
            14,
            2,
            Colors.White);

        string performer = StationHubUiTheme.FitSingleLine(font, song.Performer, rect.Size.X - 24f, 9);
        DrawString(font, new Vector2(rect.Position.X + 12f, rect.Position.Y + 92f), performer, HorizontalAlignment.Left, -1f, 9, ColAmber);

        string tagline = StationHubUiTheme.FitMultiline(font, "«" + song.Tagline + "»", rect.Size.X - 24f, 9, 3, out _);
        DrawMultilineString(
            font,
            new Vector2(rect.Position.X + 12f, rect.Position.Y + 112f),
            tagline,
            HorizontalAlignment.Left,
            rect.Size.X - 24f,
            9,
            3,
            ColText);

        int beatMs = Math.Max(180, (int)Math.Round(60000.0 / song.Bpm, MidpointRounding.AwayFromZero));
        int totalBeats = KaraokeCatalog.LeadInBeats + (song.LyricLines.Count * KaraokeCatalog.BeatsPerLine) + KaraokeCatalog.OutroBeats;
        int durationMs = (totalBeats * beatMs) + KaraokeCatalog.TailMs;
        int seconds = (int)Math.Ceiling(durationMs / 1000.0);
        string info = "ТЕМП " + song.Bpm.ToString(CultureInfo.InvariantCulture) + " BPM · ДЛИТЕЛЬНОСТЬ "
            + (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":"
            + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        DrawString(font, new Vector2(rect.Position.X + 12f, rect.Position.Y + 172f), info, HorizontalAlignment.Left, -1f, 9, ColCyan);

        // Первые две строки текста как превью.
        for (int line = 0; line < 2 && line < song.LyricLines.Count; line++)
        {
            string lyric = StationHubUiTheme.FitSingleLine(font, song.LyricLines[line], rect.Size.X - 24f, 8);
            DrawString(
                font,
                new Vector2(rect.Position.X + 12f, rect.Position.Y + 194f + (line * 14f)),
                lyric,
                HorizontalAlignment.Left,
                -1f,
                8,
                ColDim);
        }

        // Процедурный неоновый эквалайзер.
        const int bars = 11;
        float baseX = rect.Position.X + 14f;
        float baseY = rect.Position.Y + rect.Size.Y - 14f;
        for (int i = 0; i < bars; i++)
        {
            float phase = (float)_visualTime * (2.2f + (i * 0.17f)) + (i * 0.9f) + (song.Bpm * 0.031f);
            float h = 10f + (26f * (0.5f + (0.5f * MathF.Sin(phase)))) * (0.55f + (0.45f * MathF.Sin((i + 1) * 0.7f + 1.1f)));
            var bar = new Rect2(baseX + (i * 18f), baseY - h, 12f, h);
            DrawRect(bar, Alpha(i % 2 == 0 ? accent : ColPink, 0.8f));
        }
    }

    // ------------------------------------------------------------------ Номер (ритм-игра)

    private void DrawPlaying(Font font)
    {
        if (_game is null || _chart is null)
        {
            return;
        }

        KaraokeGame game = _game;
        KaraokeChart chart = _chart;
        Color accent = Rgb(chart.Song.ColorRgb);

        DrawString(
            font,
            new Vector2(28f, 66f),
            "♪ " + StationHubUiTheme.FitSingleLine(font, chart.Song.Title.ToUpperInvariant(), 380f, 14),
            HorizontalAlignment.Left,
            -1f,
            14,
            Colors.White);
        string rightInfo = StationHubUiTheme.FitSingleLine(font, chart.Song.Performer, 200f, 9)
            + " · " + chart.Song.Bpm.ToString(CultureInfo.InvariantCulture) + " BPM";
        DrawTextRight(font, 612f, 65f, rightInfo, 9, accent);

        DrawPlayingStats(font, game, chart, accent);

        // Полоса прогресса номера.
        var progressBack = new Rect2(28f, 118f, 586f, 6f);
        DrawRect(progressBack, new Color(0.04f, 0.06f, 0.1f, 0.95f));
        float progress = chart.DurationMs <= 0 ? 0f : Math.Clamp(game.PositionMs / (float)chart.DurationMs, 0f, 1f);
        DrawRect(new Rect2(progressBack.Position, new Vector2(progressBack.Size.X * progress, progressBack.Size.Y)), accent);

        DrawLyrics(font, game, chart, accent);
        DrawHighway(font, game, chart, accent);
        DrawPlayingSide(font, game, chart, accent);
    }

    private void DrawPlayingStats(Font font, KaraokeGame game, KaraokeChart chart, Color accent)
    {
        var cells = new (float X, float W, string Label, string Value, Color ValueColor)[]
        {
            (26f, 150f, "СЧЁТ", game.Score.ToString(CultureInfo.InvariantCulture), ColYellow),
            (182f, 118f, "КОМБО", "×" + game.Combo.ToString(CultureInfo.InvariantCulture), game.Combo >= 10 ? ColGreen : Colors.White),
            (306f, 132f, "ТОЧНОСТЬ", game.AccuracyPercent.ToString("0.0", CultureInfo.InvariantCulture) + "%", ColCyan),
            (444f, 170f, "ЗАЛ", ShortApplause(game.AccuracyPercent, game.MaxCombo, game.TotalNotes), accent),
        };
        foreach (var cell in cells)
        {
            var rect = new Rect2(cell.X, 74f, cell.W, 38f);
            DrawRect(rect, ColContentBg);
            DrawRect(rect, Alpha(ColDimBorder, 0.9f), false, 1f);
            DrawString(font, new Vector2(rect.Position.X + 8f, rect.Position.Y + 13f), cell.Label, HorizontalAlignment.Left, -1f, 8, ColDim);
            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 32f),
                StationHubUiTheme.FitSingleLine(font, cell.Value, cell.W - 14f, 13),
                HorizontalAlignment.Left,
                -1f,
                13,
                cell.ValueColor);
        }
    }

    private static string ShortApplause(double accuracy, int maxCombo, int totalNotes)
    {
        KaraokeApplause applause = KaraokeRules.ApplauseFor(accuracy, maxCombo, totalNotes);
        return applause switch
        {
            KaraokeApplause.Ovation => "ОВАЦИЯ!",
            KaraokeApplause.Applause => "ХЛОПАЮТ",
            KaraokeApplause.Sparse => "ПАРА ХЛОПКОВ",
            _ => "ТИШИНА",
        };
    }

    private void DrawLyrics(Font font, KaraokeGame game, KaraokeChart chart, Color accent)
    {
        int position = game.PositionMs;
        int currentLine = -1;
        for (int i = 0; i < chart.Lines.Count; i++)
        {
            KaraokeLyricLine line = chart.Lines[i];
            if (position >= line.StartMs && position < line.EndMs)
            {
                currentLine = i;
                break;
            }
        }

        if (currentLine < 0)
        {
            bool beforeStart = chart.Lines.Count > 0 && position < chart.Lines[0].StartMs;
            string caption = beforeStart ? "ВСТУПЛЕНИЕ · СЛУШАЙ БИТ" : "ПРОИГРЫШ · ЖМИ В ТАКТ";
            DrawString(font, new Vector2(28f, 158f), caption, HorizontalAlignment.Center, 584f, 13, accent);
            return;
        }

        KaraokeLyricLine current = chart.Lines[currentLine];
        if (currentLine > 0)
        {
            string previous = StationHubUiTheme.FitSingleLine(font, chart.Lines[currentLine - 1].Text, 560f, 9);
            DrawString(font, new Vector2(30f, 143f), previous, HorizontalAlignment.Center, 580f, 9, Alpha(ColDim, 0.7f));
        }

        string currentText = StationHubUiTheme.FitSingleLine(font, current.Text, 560f, 14);
        float lineProgress = Math.Clamp((position - current.StartMs) / (float)Math.Max(1, current.EndMs - current.StartMs), 0f, 1f);
        Color lyricColor = lineProgress < 0.92f ? Colors.White : ColYellow;
        DrawString(font, new Vector2(30f, 163f), currentText, HorizontalAlignment.Center, 580f, 14, lyricColor);

        if (currentLine + 1 < chart.Lines.Count)
        {
            string next = StationHubUiTheme.FitSingleLine(font, chart.Lines[currentLine + 1].Text, 560f, 9);
            DrawString(font, new Vector2(30f, 180f), next, HorizontalAlignment.Center, 580f, 9, Alpha(ColDim, 0.8f));
        }
    }

    private void DrawHighway(Font font, KaraokeGame game, KaraokeChart chart, Color accent)
    {
        float highwayW = HighwayLaneW * KaraokeCatalog.LaneCount;
        var rect = new Rect2(HighwayX, HighwayTop, highwayW, HighwayHitY - HighwayTop + 18f);
        DrawRect(rect, new Color(0.015f, 0.022f, 0.04f, 0.96f));
        DrawRect(rect, Alpha(ColDimBorder, 0.9f), false, 1f);

        for (int lane = 1; lane < KaraokeCatalog.LaneCount; lane++)
        {
            float x = HighwayX + (lane * HighwayLaneW);
            DrawLine(new Vector2(x, HighwayTop), new Vector2(x, HighwayHitY + 18f), new Color(0.18f, 0.24f, 0.38f, 0.7f), 1f);
        }

        // Пульс доли: полоса попадания вспыхивает на сильную долю.
        int beatMs = Math.Max(1, chart.BeatMs);
        float beatPhase = (game.PositionMs % beatMs) / (float)beatMs;
        float pulse = 1f - beatPhase;
        float zoneAlpha = 0.18f + (0.22f * pulse * pulse);
        var zone = new Rect2(HighwayX + 2f, HighwayHitY - 11f, highwayW - 4f, 22f);
        DrawRect(zone, Alpha(accent, zoneAlpha));
        DrawRect(zone, Alpha(accent, 0.75f), false, 1f);
        DrawLine(new Vector2(HighwayX + 2f, HighwayHitY), new Vector2(HighwayX + highwayW - 2f, HighwayHitY), Alpha(Colors.White, 0.8f), 2f);

        // Падающие ноты: ещё не оценённые и попадающие в окно видимости.
        int position = game.PositionMs;
        int nextIndex = game.NextNoteIndex;
        for (int i = nextIndex; i < chart.Notes.Count; i++)
        {
            KaraokeNote note = chart.Notes[i];
            float delta = note.TimeMs - position;
            if (delta > ApproachMs + 150f)
            {
                break;
            }

            if (delta < -250f)
            {
                continue;
            }

            float y = HighwayHitY - ((delta / ApproachMs) * (HighwayHitY - HighwayTop));
            if (y < HighwayTop - 10f || y > HighwayHitY + 16f)
            {
                continue;
            }

            int lane = Math.Clamp(note.Lane, 0, KaraokeCatalog.LaneCount - 1);
            float cx = HighwayX + (lane * HighwayLaneW) + (HighwayLaneW * 0.5f);
            var noteRect = new Rect2(cx - 30f, y - 6.5f, 60f, 13f);
            Color laneColor = LaneColors[lane];
            DrawRect(noteRect, laneColor);
            DrawRect(noteRect, new Color(0.02f, 0.02f, 0.04f, 0.9f), false, 1.5f);
            // Блик в верхней части ноты — «пластиковый» PS1-вид.
            DrawRect(new Rect2(noteRect.Position.X + 4f, noteRect.Position.Y + 2f, noteRect.Size.X - 8f, 3f), Alpha(Colors.White, 0.35f));
        }

        // Отсчёт перед первой нотой.
        int firstNoteMs = chart.Notes.Count > 0 ? chart.Notes[0].TimeMs : 0;
        if (position < firstNoteMs)
        {
            int beatsLeft = (int)Math.Ceiling((firstNoteMs - position) / (double)beatMs);
            beatsLeft = Math.Clamp(beatsLeft, 1, 4);
            DrawString(font, new Vector2(HighwayX, 280f), "ПРИГОТОВЬСЯ", HorizontalAlignment.Center, highwayW, 14, accent);
            DrawString(
                font,
                new Vector2(HighwayX, 332f),
                beatsLeft.ToString(CultureInfo.InvariantCulture),
                HorizontalAlignment.Center,
                highwayW,
                46,
                ColYellow);
            DrawString(font, new Vector2(HighwayX, 356f), "СЛУШАЙ БИТ", HorizontalAlignment.Center, highwayW, 10, ColText);
        }

        // Отклик на нажатие.
        if (_feedbackRemaining > 0f && _feedbackText.Length > 0)
        {
            float alpha = Math.Clamp(_feedbackRemaining / 0.55f, 0f, 1f);
            DrawString(
                font,
                new Vector2(HighwayX, HighwayHitY - 44f),
                _feedbackText,
                HorizontalAlignment.Center,
                highwayW,
                17,
                Alpha(_feedbackColor, alpha));
        }

        // Рубеж комбо — зал хлопает.
        if (_milestoneRemaining > 0f)
        {
            float alpha = Math.Clamp(_milestoneRemaining / 1.0f, 0f, 1f);
            string banner = "ЗАЛ ХЛОПАЕТ!  СЕРИЯ ×" + game.Combo.ToString(CultureInfo.InvariantCulture);
            var bannerRect = new Rect2(HighwayX + 22f, HighwayTop + 8f, highwayW - 44f, 22f);
            DrawRect(bannerRect, new Color(0.12f, 0.08f, 0.03f, 0.9f * alpha));
            DrawRect(bannerRect, Alpha(ColAmber, 0.85f * alpha), false, 1f);
            DrawString(
                font,
                new Vector2(bannerRect.Position.X, bannerRect.Position.Y + 15f),
                banner,
                HorizontalAlignment.Center,
                bannerRect.Size.X,
                10,
                Alpha(ColYellow, alpha));
        }
    }

    private void DrawPlayingSide(Font font, KaraokeGame game, KaraokeChart chart, Color accent)
    {
        // Левая колонка: серия и прогресс по нотам.
        var left = new Rect2(26f, 190f, 124f, 194f);
        DrawRect(left, ColContentBg);
        DrawRect(left, Alpha(ColDimBorder, 0.9f), false, 1f);
        DrawString(font, new Vector2(left.Position.X, left.Position.Y + 16f), "СЕРИЯ", HorizontalAlignment.Center, left.Size.X, 9, ColDim);
        DrawString(
            font,
            new Vector2(left.Position.X, left.Position.Y + 52f),
            game.Combo.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment.Center,
            left.Size.X,
            30,
            game.Combo >= 10 ? ColYellow : Colors.White);
        DrawLine(
            new Vector2(left.Position.X + 10f, left.Position.Y + 64f),
            new Vector2(left.Position.X + left.Size.X - 10f, left.Position.Y + 64f),
            ColDimBorder,
            1f);
        DrawString(font, new Vector2(left.Position.X + 10f, left.Position.Y + 82f), "МАКС. СЕРИЯ", HorizontalAlignment.Left, -1f, 8, ColDim);
        DrawString(
            font,
            new Vector2(left.Position.X + 10f, left.Position.Y + 98f),
            game.MaxCombo.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment.Left,
            -1f,
            12,
            ColText);
        DrawString(font, new Vector2(left.Position.X + 10f, left.Position.Y + 120f), "НОТЫ", HorizontalAlignment.Left, -1f, 8, ColDim);
        DrawString(
            font,
            new Vector2(left.Position.X + 10f, left.Position.Y + 136f),
            game.JudgedCount.ToString(CultureInfo.InvariantCulture) + " / " + game.TotalNotes.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment.Left,
            -1f,
            12,
            ColText);
        DrawString(font, new Vector2(left.Position.X + 10f, left.Position.Y + 158f), "ПРОМАХИ", HorizontalAlignment.Left, -1f, 8, ColDim);
        DrawString(
            font,
            new Vector2(left.Position.X + 10f, left.Position.Y + 174f),
            game.MissCount.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment.Left,
            -1f,
            12,
            game.MissCount > 0 ? ColRed : ColGreen);

        // Правая колонка: зал и декоративный эквалайзер.
        var right = new Rect2(490f, 190f, 124f, 194f);
        DrawRect(right, ColContentBg);
        DrawRect(right, Alpha(ColDimBorder, 0.9f), false, 1f);
        DrawString(font, new Vector2(right.Position.X, right.Position.Y + 16f), "РЕАКЦИЯ ЗАЛА", HorizontalAlignment.Center, right.Size.X, 9, ColDim);
        string hall = ShortApplause(game.AccuracyPercent, game.MaxCombo, game.TotalNotes);
        DrawString(
            font,
            new Vector2(right.Position.X + 6f, right.Position.Y + 42f),
            StationHubUiTheme.FitSingleLine(font, hall, right.Size.X - 12f, 11),
            HorizontalAlignment.Center,
            right.Size.X - 12f,
            11,
            accent);

        // Аплодисменты: 5 «ладош»-столбиков, прыгающих тем активнее, чем выше уровень зала.
        KaraokeApplause level = KaraokeRules.ApplauseFor(game.AccuracyPercent, game.MaxCombo, game.TotalNotes);
        int energy = level switch
        {
            KaraokeApplause.Ovation => 5,
            KaraokeApplause.Applause => 4,
            KaraokeApplause.Sparse => 2,
            _ => 1,
        };
        for (int i = 0; i < 5; i++)
        {
            float x = right.Position.X + 14f + (i * 20f);
            float baseHeight = 8f + (4f * i);
            float jump = i < energy
                ? MathF.Abs(MathF.Sin(((float)_visualTime * (4.2f + (i * 0.35f))) + (i * 0.8f))) * (10f + (3f * i))
                : 0f;
            float h = baseHeight + jump;
            var bar = new Rect2(x, right.Position.Y + 148f - h, 12f, h);
            DrawRect(bar, i < energy ? Alpha(accent, 0.85f) : new Color(0.16f, 0.2f, 0.3f, 0.8f));
        }

        DrawString(font, new Vector2(right.Position.X + 8f, right.Position.Y + 170f), "ЖМИ В ТАКТ:", HorizontalAlignment.Left, -1f, 8, ColDim);
        DrawString(font, new Vector2(right.Position.X + 8f, right.Position.Y + 184f), "SPACE · ENTER · A", HorizontalAlignment.Left, -1f, 9, ColYellow);
    }

    // ------------------------------------------------------------------ Итоги номера

    private void DrawResults(Font font)
    {
        if (_result is null || _chart is null)
        {
            return;
        }

        KaraokeResult result = _result;
        Color accent = Rgb(_chart.Song.ColorRgb);
        Color rankColor = RankColor(result.Rank);

        DrawString(font, new Vector2(28f, 64f), "НОМЕР ОТПЕТ", HorizontalAlignment.Center, 584f, 10, ColDim);
        DrawString(
            font,
            new Vector2(28f, 86f),
            StationHubUiTheme.FitSingleLine(font, "♪ " + result.SongTitle, 560f, 15),
            HorizontalAlignment.Center,
            584f,
            15,
            accent);
        DrawString(
            font,
            new Vector2(28f, 102f),
            StationHubUiTheme.FitSingleLine(font, _chart.Song.Performer, 560f, 9),
            HorizontalAlignment.Center,
            584f,
            9,
            ColDim);

        // Левая карточка: ранг, точность, счёт.
        var left = new Rect2(26f, 112f, 220f, 246f);
        DrawRect(left, ColContentBg);
        DrawRect(left, Alpha(rankColor, 0.9f), false, 2f);
        float pop = Math.Clamp(_resultTime / 0.35f, 0f, 1f);
        float rankScale = 0.7f + (0.3f * pop);
        DrawString(
            font,
            new Vector2(left.Position.X, left.Position.Y + 84f + ((1f - rankScale) * 30f)),
            result.Rank.ToString(),
            HorizontalAlignment.Center,
            left.Size.X,
            96,
            rankColor);
        DrawString(
            font,
            new Vector2(left.Position.X, left.Position.Y + 106f),
            KaraokeRules.RankTitle(result.Rank),
            HorizontalAlignment.Center,
            left.Size.X,
            11,
            Colors.White);
        DrawLine(
            new Vector2(left.Position.X + 14f, left.Position.Y + 116f),
            new Vector2(left.Position.X + left.Size.X - 14f, left.Position.Y + 116f),
            Alpha(rankColor, 0.5f),
            1f);
        DrawString(
            font,
            new Vector2(left.Position.X, left.Position.Y + 138f),
            "ТОЧНОСТЬ " + result.AccuracyPercent.ToString("0.0", CultureInfo.InvariantCulture) + "%",
            HorizontalAlignment.Center,
            left.Size.X,
            11,
            ColCyan);
        DrawString(
            font,
            new Vector2(left.Position.X, left.Position.Y + 158f),
            "МАКС. СЕРИЯ ×" + result.MaxCombo.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment.Center,
            left.Size.X,
            11,
            result.MaxCombo >= 10 ? ColGreen : ColText);
        DrawString(
            font,
            new Vector2(left.Position.X, left.Position.Y + 190f),
            "СЧЁТ",
            HorizontalAlignment.Center,
            left.Size.X,
            9,
            ColDim);
        DrawString(
            font,
            new Vector2(left.Position.X, left.Position.Y + 214f),
            result.Score.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment.Center,
            left.Size.X,
            22,
            ColYellow);
        int best = _records.BestScore(result.SongIndex);
        if (_newRecord)
        {
            float blink = 0.6f + (0.4f * MathF.Sin((float)_resultTime * 6f));
            DrawString(
                font,
                new Vector2(left.Position.X, left.Position.Y + 236f),
                "★ НОВЫЙ РЕКОРД ПЕСНИ! ★",
                HorizontalAlignment.Center,
                left.Size.X,
                9,
                Alpha(ColAmber, blink));
        }
        else
        {
            DrawString(
                font,
                new Vector2(left.Position.X, left.Position.Y + 236f),
                // Рекорды ведутся по каждой песне отдельно (KaraokeRecords), поэтому подпись
                // честно говорит про песню, а не про всю смену.
                "РЕКОРД ПЕСНИ: " + best.ToString(CultureInfo.InvariantCulture),
                HorizontalAlignment.Center,
                left.Size.X,
                9,
                ColDim);
        }

        // Правая карточка: расшифровка попаданий, аплодисменты и реплика.
        var right = new Rect2(260f, 112f, 354f, 246f);
        DrawRect(right, ColContentBg);
        DrawRect(right, Alpha(ColDimBorder, 0.9f), false, 1f);
        var rows = new (string Label, int Value, Color Color)[]
        {
            ("ИДЕАЛЬНО", result.PerfectCount, ColYellow),
            ("ОТЛИЧНО", result.GreatCount, ColGreen),
            ("НОРМАЛЬНО", result.GoodCount, ColCyan),
            ("ПРОПУЩЕНО", result.MissCount, ColRed),
            ("НЕ В ТАКТ", result.OffBeatCount, ColOrange),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = right.Position.Y + 24f + (i * 20f);
            DrawString(font, new Vector2(right.Position.X + 14f, y), rows[i].Label, HorizontalAlignment.Left, -1f, 10, ColDim);
            DrawTextRight(font, right.Position.X + right.Size.X - 14f, y, rows[i].Value.ToString(CultureInfo.InvariantCulture), 10, rows[i].Color);
        }

        DrawLine(
            new Vector2(right.Position.X + 12f, right.Position.Y + 118f),
            new Vector2(right.Position.X + right.Size.X - 12f, right.Position.Y + 118f),
            ColDimBorder,
            1f);

        Color applauseColor = result.Applause switch
        {
            KaraokeApplause.Ovation => ColYellow,
            KaraokeApplause.Applause => ColGreen,
            KaraokeApplause.Sparse => ColCyan,
            _ => ColDim,
        };
        float clapActive = result.Applause >= KaraokeApplause.Applause ? 1f : (result.Applause == KaraokeApplause.Sparse ? 0.5f : 0f);
        for (int i = 0; i < 9; i++)
        {
            float x = right.Position.X + 18f + (i * 16f);
            float phase = (float)_resultTime * (6f + (i * 0.3f)) + (i * 1.1f);
            float jump = clapActive > 0f ? MathF.Abs(MathF.Sin(phase)) * clapActive * (result.Applause == KaraokeApplause.Ovation ? 14f : 8f) : 0f;
            float h = 8f + jump;
            DrawRect(new Rect2(x, right.Position.Y + 152f - h, 10f, h), Alpha(applauseColor, 0.85f));
        }

        DrawString(
            font,
            new Vector2(right.Position.X, right.Position.Y + 178f),
            result.ApplauseText,
            HorizontalAlignment.Center,
            right.Size.X,
            13,
            applauseColor);

        string comment = StationHubUiTheme.FitMultiline(font, "«" + result.Comment + "»", right.Size.X - 28f, 10, 2, out _);
        DrawMultilineString(
            font,
            new Vector2(right.Position.X + 14f, right.Position.Y + 204f),
            comment,
            HorizontalAlignment.Center,
            right.Size.X - 28f,
            10,
            2,
            ColText);

        Rect2 retryRect = RetryButtonRect();
        int retryTarget = AddClickTarget(retryRect, ClickAction.Retry, 0);
        bool retryHover = retryTarget == _hoverIndex;
        DrawRect(retryRect, retryHover ? ColHighlight : new Color(0.09f, 0.05f, 0.1f, 0.94f));
        DrawRect(retryRect, retryHover ? ColYellow : ColPink, false, 2f);
        DrawString(
            font,
            new Vector2(retryRect.Position.X, retryRect.Position.Y + 22f),
            "ЕЩЁ РАЗ  [Enter / Space / A]",
            HorizontalAlignment.Center,
            retryRect.Size.X,
            11,
            retryHover ? ColYellow : ColAmber);

        Rect2 backRect = BackButtonRect();
        int backTarget = AddClickTarget(backRect, ClickAction.Back, 0);
        bool backHover = backTarget == _hoverIndex;
        DrawRect(backRect, backHover ? ColHighlight : ColChoiceBg);
        DrawRect(backRect, backHover ? ColCyan : Alpha(ColDimBorder, 0.95f), false, 1.5f);
        DrawString(
            font,
            new Vector2(backRect.Position.X, backRect.Position.Y + 22f),
            "К ВЫБОРУ  [Esc / B]",
            HorizontalAlignment.Center,
            backRect.Size.X,
            11,
            backHover ? ColCyan : ColText);
    }

    private static Color RankColor(KaraokeRank rank) => rank switch
    {
        KaraokeRank.S => new Color(1.0f, 0.86f, 0.32f),
        KaraokeRank.A => new Color(0.5f, 0.99f, 0.2f),
        KaraokeRank.B => new Color(0.2f, 0.9f, 0.95f),
        KaraokeRank.C => new Color(1.0f, 0.66f, 0.3f),
        _ => new Color(1.0f, 0.36f, 0.32f),
    };

    // ------------------------------------------------------------------ Помощники

    private int AddClickTarget(Rect2 rect, ClickAction action, int index)
    {
        _clickTargets.Add(new ClickTarget(rect, action, index));
        return _clickTargets.Count - 1;
    }

    private void DrawTextRight(Font font, float rightX, float baselineY, string text, int fontSize, Color color)
    {
        Vector2 size = font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize);
        DrawString(font, new Vector2(rightX - size.X, baselineY), text, HorizontalAlignment.Left, -1f, fontSize, color);
    }

    private static Color Alpha(Color color, float alpha) => new(color.R, color.G, color.B, Math.Clamp(alpha, 0f, 1f));

    private static Color Rgb(uint rgb) => new(
        ((rgb >> 16) & 0xFF) / 255f,
        ((rgb >> 8) & 0xFF) / 255f,
        (rgb & 0xFF) / 255f);
}
