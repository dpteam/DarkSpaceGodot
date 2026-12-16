using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Minigames;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.UI.Gameplay.Minigames;

public partial class ArcadeMatchPanel
{
    private static readonly Color ColGreen = new(0.49f, 0.99f, 0.0f);
    private static readonly Color ColCyan = new(0.0f, 0.9f, 0.9f);
    private static readonly Color ColText = new(0.86f, 0.91f, 0.96f);
    private static readonly Color ColDim = new(0.5f, 0.6f, 0.75f);
    private static readonly Color ColYellow = new(1.0f, 0.82f, 0.28f);
    private static readonly Color ColRed = new(1.0f, 0.32f, 0.28f);
    private static readonly Color ColPanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color ColContentBg = new(0.018f, 0.028f, 0.048f, 0.94f);
    private static readonly Color ColHighlight = new(0.10f, 0.20f, 0.11f, 0.92f);
    private static readonly Color ColChoiceBg = new(0.02f, 0.03f, 0.05f, 0.84f);
    private static readonly Color ColDimBorder = new(0.22f, 0.38f, 0.26f, 0.85f);
    private static readonly Color ColBackdrop = new(0.0f, 0.0f, 0.0f, 0.72f);

    private const float PanelX = 14f;
    private const float PanelY = 8f;
    private const float PanelW = 612f;
    private const float PanelH = 464f;
    private const float ContentX = 24f;
    private const float ContentY = 48f;
    private const float ContentW = 592f;
    private const float ContentH = 368f;
    private const float FooterDividerY = 427f;
    private const float FooterLine1Y = 442f;
    private const float FooterLine2Y = 458f;
    private const float GameAreaX = 30f;
    private const float GameAreaY = 134f;
    private const float GameAreaW = 580f;
    private const float GameAreaH = 240f;

    private static readonly Vector2 MatchDartsCenter = new(190f, 254f);
    private const float MatchDartsRadius = 104f;
    private const int MatchDartsFontSize = 8;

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
        DrawContentFrame();
        ArcadeTableView? view = CurrentView();
        if (view is null)
        {
            DrawMenu(font);
        }
        else
        {
            DrawTable(font, view);
        }

        DrawFooter(font);
    }

    // ------------------------------------------------------------------ Каркас

    private void DrawPanelFrame(Font font)
    {
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, ColPanelBg);
        DrawRect(panel, ColGreen, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            Alpha(ColCyan, 0.42f),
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

        DrawString(
            font,
            new Vector2(26f, 32f),
            "АРКАДА «АРХИМАНДРИТ-16» · СЕТЕВОЙ СТОЛ",
            HorizontalAlignment.Left,
            -1f,
            15,
            ColGreen);
        string status = NetworkStatusLabel();
        DrawTextRight(font, 612f, 31f, status, 9, ColCyan);
        DrawLine(new Vector2(26f, 40f), new Vector2(614f, 40f), ColDimBorder, 1f);
    }

    private string NetworkStatusLabel()
    {
        NetSession? net = _net ?? NetSession.Instance;
        if (net is null || !net.IsActive)
        {
            return "ВНЕ СЕТИ";
        }

        string role = net.IsHost ? "ХОСТ КОМНАТЫ" : "КЛИЕНТ";
        string name = net.LocalName;
        if (name.Length > 14)
        {
            name = name[..14] + "…";
        }

        return role + " · " + name;
    }

    private void DrawContentFrame()
    {
        var rect = new Rect2(ContentX, ContentY, ContentW, ContentH);
        DrawRect(rect, ColContentBg);
        DrawRect(rect, Alpha(ColDimBorder, 0.75f), false, 1f);
    }

    private void DrawFooter(Font font)
    {
        DrawLine(new Vector2(26f, FooterDividerY), new Vector2(614f, FooterDividerY), ColDimBorder, 1f);
        (string line1, string line2) = FooterHints();
        DrawString(
            font,
            new Vector2(28f, FooterLine1Y),
            FitSingleLine(font, line1, 584f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            ColText);
        Color noticeColor = _noticeIsError ? ColRed : ColYellow;
        string second = _notice.Length > 0 ? _notice : line2;
        DrawString(
            font,
            new Vector2(28f, FooterLine2Y),
            FitSingleLine(font, second, 584f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            _notice.Length > 0 ? noticeColor : ColDim);
    }

    private (string Line1, string Line2) FooterHints()
    {
        ArcadeTableView? view = CurrentView();
        if (view is null)
        {
            return (
                "↑↓/WASD — выбор · Enter/Space/A — создать/занять место · X — наблюдать · M/Back — стол · Esc/B — назад",
                "Геймпад: D-pad/стик — выбор · A — подтвердить · X — наблюдать · B — назад · мышь: клик по строке/кнопке");
        }

        if (!ArcadeTableRules.TryParseKind(view.Kind, out ArcadeGameKind kind))
        {
            return ("Esc — выйти из-за стола", "Геймпад: B/Start — выйти");
        }

        switch ((ArcadeTablePhase)view.Phase)
        {
            case ArcadeTablePhase.Waiting:
                return (
                    "Enter/A — готовность (у хоста — старт) · X — пригласить в чат · Esc/B — выйти из-за стола",
                    "Геймпад: D-pad/стик — выбор · A — подтвердить/готов · X — пригласить · B — выйти · мышь: кнопки");
            case ArcadeTablePhase.Finished:
                return (
                    "Enter/A — реванш · X — пригласить в чат · Esc/B — выйти из-за стола",
                    "Геймпад: A — голос за реванш · X — пригласить · B — выйти · мышь: кнопки");
            case ArcadeTablePhase.Playing:
                return kind switch
                {
                    ArcadeGameKind.Snake => (
                        "↑↓←→/WASD — поворот · Esc/B — выйти из-за стола · Enter/A — подтвердить",
                        "Геймпад: D-pad/стик — поворот · B/Start — выйти · мышь: кнопка «ВЫЙТИ»"),
                    ArcadeGameKind.Darts => (
                        "←→/AD — сектор · ↑↓/WS — сила · Space/Enter/A — бросок · X — выровнять · Esc/B — выйти",
                        "Геймпад: D-pad/стик — прицел и сила · A — бросок · X — выровнять · B — выйти · мышь: «БРОСОК»/«ВЫЙТИ»"),
                    _ => (
                        "Enter/A — взять · S/↓/X — хватит · ←→/AD — ставка · Space/Enter — раздать · Esc/B — выйти",
                        "Геймпад: A — взять/раздать · X/↓ — хватит · D-pad ←→ — ставка · B — выйти · мышь: кнопки"),
                };
            default:
                return ("Esc/B — назад", "Геймпад: B — назад");
        }
    }

    // ------------------------------------------------------------------ Меню

    private void DrawMenu(Font font)
    {
        ClampMenuScroll();
        DrawString(font, new Vector2(34f, 70f), "СЕТЕВЫЕ СТОЛЫ В БУФЕТЕ «УСТАЛЫЙ ШТУРМАН»", HorizontalAlignment.Left, -1f, 12, ColGreen);
        int tables = SortedTables().Count;
        DrawTextRight(font, 608f, 70f, "СТОЛОВ: " + Int(tables), 9, ColCyan);
        DrawLine(new Vector2(32f, 78f), new Vector2(608f, 78f), ColDimBorder, 1f);

        int count = MenuEntryCount();
        const float rowX = 32f;
        const float rowY = 84f;
        const float rowW = 576f;
        const float rowH = 32f;

        for (int i = 0; i < count; i++)
        {
            MenuEntry entry = GetMenuEntry(i);
            var row = new Rect2(rowX, rowY + (i * rowH), rowW, rowH - 3f);
            bool selected = i == _menuIndex;
            bool hasObserve = entry.Kind == MenuEntryTable;
            var mainRect = hasObserve ? new Rect2(row.Position, new Vector2(row.Size.X - 86f, row.Size.Y)) : row;
            int targetIndex = AddClickTarget(mainRect, () => ActivateMenuEntry(entry), i);
            bool hover = targetIndex == _hoverIndex;
            Color accent = entry.Kind == MenuEntryCreate ? ColGreen : entry.Kind == MenuEntryBack ? ColCyan : ColCyan;
            DrawRect(mainRect, selected || hover ? ColHighlight : ColChoiceBg);
            DrawRect(mainRect, selected ? accent : (hover ? ColText : Alpha(ColDimBorder, 0.8f)), false, selected ? 1.5f : 1f);
            if (selected)
            {
                DrawRect(new Rect2(mainRect.Position.X, mainRect.Position.Y, 3f, mainRect.Size.Y), accent);
            }

            Color titleColor = selected ? accent : (hover ? ColText : ColText);
            DrawString(
                font,
                new Vector2(mainRect.Position.X + 10f, row.Position.Y + 13f),
                FitSingleLine(font, entry.Title, mainRect.Size.X - 16f, 11),
                HorizontalAlignment.Left,
                -1f,
                11,
                titleColor);
            DrawString(
                font,
                new Vector2(mainRect.Position.X + 10f, row.Position.Y + 25f),
                FitSingleLine(font, entry.Subtitle, mainRect.Size.X - 16f, 8),
                HorizontalAlignment.Left,
                -1f,
                8,
                ColDim);

            if (hasObserve)
            {
                var observeRect = new Rect2(row.Position.X + row.Size.X - 82f, row.Position.Y, 82f, row.Size.Y);
                int observeIndex = AddClickTarget(observeRect, () => JoinTable(entry.TableId, observe: true), i);
                bool observeHover = observeIndex == _hoverIndex;
                DrawRect(observeRect, observeHover ? ColHighlight : ColChoiceBg);
                DrawRect(observeRect, observeHover ? ColYellow : Alpha(ColDimBorder, 0.8f), false, 1f);
                DrawTextCentered(
                    font,
                    observeRect.Position.X + (observeRect.Size.X * 0.5f),
                    observeRect.Position.Y + 20f,
                    "НАБЛЮД.",
                    8,
                    observeHover ? ColYellow : ColDim);
            }
        }

        if (tables == 0)
        {
            DrawTextCentered(font, 320f, 196f, "Столов пока нет — создайте первый и пригласите экипаж в чат.", 10, ColDim);
        }
        else if (tables > MaxVisibleMenuTables)
        {
            DrawTextCentered(font, 320f, 404f, "↑↓ — прокрутка списка столов", 8, ColDim);
        }
    }

    private void ActivateMenuEntry(MenuEntry entry)
    {
        if (entry.Kind == MenuEntryCreate)
        {
            CreateSelectedTable();
        }
        else if (entry.Kind == MenuEntryTable)
        {
            JoinTable(entry.TableId, observe: false);
        }
        else
        {
            Close();
        }
    }

    // ------------------------------------------------------------------ Стол

    private void DrawTable(Font font, ArcadeTableView view)
    {
        bool kindOk = ArcadeTableRules.TryParseKind(view.Kind, out ArcadeGameKind kind);
        string kindTitle = kindOk ? ArcadeTableRules.KindTitle(kind).ToUpperInvariant() : view.Kind.ToUpperInvariant();
        DrawString(
            font,
            new Vector2(34f, 67f),
            FitSingleLine(font, $"СТОЛ {view.TableId} · {kindTitle} · {PhaseLabel(view)}", 360f, 11),
            HorizontalAlignment.Left,
            -1f,
            11,
            ColGreen);

        string info = view.Phase == (int)ArcadeTablePhase.Playing && view.RoundCount > 0
            ? $"РАУНД {Int(Math.Min(view.RoundIndex + 1, view.RoundCount))}/{Int(view.RoundCount)} · МАТЧ {Int(view.MatchIndex + 1)}"
            : $"МАТЧ {Int(view.MatchIndex + 1)} · 0x{(view.MatchSeed & 0xFFFFFFFFUL).ToString("X8", CultureInfo.InvariantCulture)}";
        DrawTextRight(font, 608f, 67f, info, 8, ColCyan);

        DrawSeatChips(font, view);
        DrawObserversLine(font, view);

        if (kindOk)
        {
            switch (kind)
            {
                case ArcadeGameKind.Snake:
                    DrawSnakeGame(font, view);
                    break;
                case ArcadeGameKind.Darts:
                    DrawDartsGame(font, view);
                    break;
                default:
                    DrawCardsGame(font, view);
                    break;
            }
        }

        if (view.Phase == (int)ArcadeTablePhase.Finished)
        {
            DrawFinishedOverlay(font, view, kindOk ? kind : ArcadeGameKind.Snake);
        }

        DrawTableActionBar(font, view, kindOk ? kind : ArcadeGameKind.Snake);
    }

    private void DrawSeatChips(Font font, ArcadeTableView view)
    {
        int slots = Math.Clamp(view.MaxSeats, ArcadeTableRules.MinSeats, ArcadeTableRules.MaxSeats);
        float width = 576f;
        float gap = 6f;
        float chipW = (width - (gap * (slots - 1))) / slots;
        const float chipY = 74f;
        const float chipH = 36f;
        int localId = (_net ?? NetSession.Instance)?.LocalPlayerId ?? 0;

        for (int slot = 0; slot < slots; slot++)
        {
            ArcadeSeatView? seat = null;
            for (int i = 0; i < view.Seats.Count; i++)
            {
                if (view.Seats[i].SeatIndex == slot)
                {
                    seat = view.Seats[i];
                    break;
                }
            }

            var rect = new Rect2(32f + (slot * (chipW + gap)), chipY, chipW, chipH);
            bool isLocal = seat is not null && seat.PlayerId == localId;
            bool isActive = view.Phase == (int)ArcadeTablePhase.Playing && view.ActivePlayerId > 0
                && seat is not null && seat.PlayerId == view.ActivePlayerId;
            DrawRect(rect, isLocal ? ColHighlight : ColChoiceBg);
            Color border = isActive ? ColYellow : (isLocal ? ColGreen : Alpha(ColDimBorder, 0.8f));
            DrawRect(rect, border, false, isActive || isLocal ? 1.5f : 1f);

            if (seat is null)
            {
                DrawTextCentered(font, rect.Position.X + (chipW * 0.5f), chipY + 22f, "— свободно —", 8, ColDim);
                continue;
            }

            string name = seat.Name;
            if (seat.IsHost)
            {
                name = "★ " + name;
            }

            DrawString(
                font,
                new Vector2(rect.Position.X + 6f, chipY + 14f),
                FitSingleLine(font, name, chipW - 10f, 9),
                HorizontalAlignment.Left,
                -1f,
                9,
                isActive ? ColYellow : (isLocal ? ColGreen : ColText));

            string status;
            if (!seat.Connected)
            {
                status = "ВЫШЕЛ";
            }
            else if (view.Phase == (int)ArcadeTablePhase.Waiting)
            {
                status = seat.Ready ? "ГОТОВ" : "ЖДЁТ";
            }
            else if (view.Phase == (int)ArcadeTablePhase.Finished)
            {
                status = seat.RematchVote ? "РЕВАНШ ✓" : "ИТОГ";
            }
            else
            {
                status = isActive ? "ХОДИТ" : "В ИГРЕ";
            }

            DrawString(
                font,
                new Vector2(rect.Position.X + 6f, chipY + 29f),
                FitSingleLine(font, $"{status} · {Int(seat.Score)}", chipW - 10f, 8),
                HorizontalAlignment.Left,
                -1f,
                8,
                seat.Connected ? (seat.Ready || view.Phase != (int)ArcadeTablePhase.Waiting ? ColCyan : ColDim) : ColDim);
        }
    }

    private void DrawObserversLine(Font font, ArcadeTableView view)
    {
        var names = new List<string>();
        for (int i = 0; i < view.Observers.Count && i < 4; i++)
        {
            names.Add(view.Observers[i].Name);
        }

        string observeLine = names.Count > 0
            ? "Наблюдатели: " + string.Join(", ", names) + (view.Observers.Count > 4 ? "…" : string.Empty)
            : "Наблюдатели: —";
        DrawString(
            font,
            new Vector2(34f, 126f),
            FitSingleLine(font, observeLine, 360f, 8),
            HorizontalAlignment.Left,
            -1f,
            8,
            ColDim);

        if (view.Phase == (int)ArcadeTablePhase.Playing && view.TimerMs > 0)
        {
            string timer = "ТАЙМЕР: " + (view.TimerMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " с";
            DrawTextRight(font, 608f, 126f, timer, 8, view.TimerMs <= 5000 ? ColRed : ColYellow);
        }
    }

    // ------------------------------------------------------------------ Змейка

    private void DrawSnakeGame(Font font, ArcadeTableView view)
    {
        int count = view.Snake.Count;
        if (count == 0)
        {
            DrawTextCentered(font, 320f, 250f, "Ожидание состояния змеек…", 10, ColDim);
            return;
        }

        int cols = count <= 1 ? 1 : 2;
        int rows = count <= 2 ? 1 : 2;
        float cellW = GameAreaW / cols;
        float cellH = GameAreaH / rows;
        int localId = (_net ?? NetSession.Instance)?.LocalPlayerId ?? 0;
        ArcadeSeatView? localSeat = FindSeat(view, localId);

        for (int i = 0; i < count; i++)
        {
            ArcadeSnakeSeatView snake = view.Snake[i];
            int col = i % cols;
            int row = i / cols;
            float boxX = GameAreaX + (col * cellW);
            float boxY = GameAreaY + (row * cellH);
            bool isLocal = localSeat is not null && snake.PlayerId == localId;

            var box = new Rect2(boxX + 2f, boxY + 2f, cellW - 4f, cellH - 4f);
            DrawRect(box, Alpha(ColChoiceBg, 0.55f));
            DrawRect(box, isLocal ? ColGreen : Alpha(ColDimBorder, 0.7f), false, isLocal ? 1.5f : 1f);

            const float headerH = 16f;
            const float pad = 4f;
            float maxBoardW = cellW - (pad * 2f) - 4f;
            float maxBoardH = cellH - headerH - (pad * 2f) - 4f;
            float cell = Math.Min(maxBoardW / SnakeRules.DefaultWidth, maxBoardH / SnakeRules.DefaultHeight);
            float boardW = cell * SnakeRules.DefaultWidth;
            float boardH = cell * SnakeRules.DefaultHeight;
            float boardX = boxX + ((cellW - boardW) * 0.5f);
            float boardY = boxY + headerH + pad + ((maxBoardH - boardH) * 0.5f);

            string name = NameOf(view, snake.PlayerId);
            string status = snake.Status == (int)SnakeStatus.GameOver ? " · КОНЕЦ" : string.Empty;
            DrawString(
                font,
                new Vector2(boxX + 6f, boxY + 14f),
                FitSingleLine(font, $"{name} · {Int(snake.Score)}{status}", cellW - 12f, 9),
                HorizontalAlignment.Left,
                -1f,
                9,
                isLocal ? ColGreen : ColText);

            var board = new Rect2(boardX, boardY, boardW, boardH);
            DrawRect(board, new Color(0.02f, 0.035f, 0.045f));
            DrawRect(new Rect2(boardX - 1.5f, boardY - 1.5f, boardW + 3f, boardH + 3f), Alpha(ColCyan, 0.5f), false, 1f);

            if (snake.HasFood)
            {
                var food = new Rect2(
                    boardX + (snake.Food.X * cell) + (cell * 0.15f),
                    boardY + (snake.Food.Y * cell) + (cell * 0.15f),
                    Math.Max(1.5f, cell * 0.7f),
                    Math.Max(1.5f, cell * 0.7f));
                DrawRect(food, ColRed);
            }

            int bodyCount = snake.Body.Count;
            for (int b = bodyCount - 1; b >= 0; b--)
            {
                ArcadeGridPointView point = snake.Body[b];
                var rect = new Rect2(
                    boardX + (point.X * cell) + 1f,
                    boardY + (point.Y * cell) + 1f,
                    Math.Max(1.5f, cell - 2f),
                    Math.Max(1.5f, cell - 2f));
                Color color;
                if (b == 0)
                {
                    color = isLocal ? ColGreen : ColYellow;
                }
                else
                {
                    float t = bodyCount > 1 ? (float)b / (bodyCount - 1) : 0f;
                    color = new Color(0.30f, 0.82f, 0.08f).Lerp(new Color(0.0f, 0.6f, 0.66f), t);
                }

                DrawRect(rect, color);
            }
        }
    }

    // ------------------------------------------------------------------ Дартс

    private void DrawDartsGame(Font font, ArcadeTableView view)
    {
        Vector2 center = MatchDartsCenter;
        float radius = MatchDartsRadius;
        DrawCircle(center, radius + 4f, new Color(0.03f, 0.045f, 0.065f));
        DrawArc(center, radius + 4f, 0f, Mathf.Tau, 72, Alpha(ColDim, 0.8f), 1.5f);

        for (int i = 0; i < DartsRules.SectorCount; i++)
        {
            double startDeg = (i * DartsRules.SectorArcDegrees) - (DartsRules.SectorArcDegrees * 0.5);
            double endDeg = startDeg + DartsRules.SectorArcDegrees;
            Color singleColor = i % 2 == 0 ? new Color(0.055f, 0.075f, 0.105f) : new Color(0.80f, 0.76f, 0.62f);
            Color ringColor = i % 2 == 0 ? new Color(0.78f, 0.16f, 0.16f) : new Color(0.14f, 0.72f, 0.30f);
            DrawDartWedge(center, (float)(radius * DartsRules.OuterBullRadius), radius, startDeg, endDeg, singleColor);
            DrawDartWedge(center, (float)(radius * DartsRules.TripleInnerRadius), (float)(radius * DartsRules.TripleOuterRadius), startDeg, endDeg, ringColor);
            DrawDartWedge(center, (float)(radius * DartsRules.DoubleInnerRadius), (float)(radius * DartsRules.DoubleOuterRadius), startDeg, endDeg, ringColor);
        }

        for (int i = 0; i < DartsRules.SectorCount; i++)
        {
            double boundaryDeg = (i * DartsRules.SectorArcDegrees) - (DartsRules.SectorArcDegrees * 0.5);
            Vector2 outer = MatchDartsPolar(center, radius, boundaryDeg);
            Vector2 inner = MatchDartsPolar(center, radius * DartsRules.OuterBullRadius, boundaryDeg);
            DrawLine(inner, outer, new Color(0.02f, 0.03f, 0.04f, 0.55f), 1f);
        }

        DrawCircle(center, radius * (float)DartsRules.OuterBullRadius, new Color(0.14f, 0.72f, 0.30f));
        DrawCircle(center, radius * (float)DartsRules.InnerBullRadius, new Color(0.78f, 0.16f, 0.16f));
        DrawArc(center, radius * (float)DartsRules.OuterBullRadius, 0f, Mathf.Tau, 32, new Color(0.02f, 0.03f, 0.04f, 0.55f), 1f);
        DrawArc(center, radius, 0f, Mathf.Tau, 72, Alpha(ColText, 0.7f), 1.5f);

        int aimSectorIndex = DartsRules.SectorIndexAtAngle(_dartsAimDegrees);
        for (int i = 0; i < DartsRules.SectorCount; i++)
        {
            double angle = i * DartsRules.SectorArcDegrees;
            Vector2 pos = MatchDartsPolar(center, radius + 11f, angle);
            string label = DartsRules.Sectors[i].ToString(CultureInfo.InvariantCulture);
            Color color = i == aimSectorIndex ? ColYellow : ColText;
            DrawTextCentered(font, pos.X, pos.Y + 2.5f, label, MatchDartsFontSize, color);
        }

        // Локальный прицел (предпросмотр): угол/сила, ожидаемые очки.
        DartSegment predicted = DartsRules.Resolve(_dartsAimDegrees, DartsRules.RadiusForPower(_dartsPower));
        double predictedRadius = DartsRules.RadiusForPower(_dartsPower);
        float aimLineRadius = (float)Math.Min(Math.Max(predictedRadius, 0.12), 1.0) * radius;
        Vector2 aimPoint = MatchDartsPolar(center, aimLineRadius, _dartsAimDegrees);
        DrawLine(center, aimPoint, Alpha(ColCyan, 0.85f), 2f);
        Vector2 predictedPoint = MatchDartsPolar(center, (float)Math.Min(predictedRadius, 1.12) * radius, _dartsAimDegrees);
        Color predictedColor = predicted.Ring == DartRing.Miss ? ColRed : ColCyan;
        DrawArc(predictedPoint, 6f, 0f, Mathf.Tau, 20, predictedColor, 2f);
        DrawLine(predictedPoint + new Vector2(-3.5f, 0f), predictedPoint + new Vector2(3.5f, 0f), predictedColor, 1.5f);
        DrawLine(predictedPoint + new Vector2(0f, -3.5f), predictedPoint + new Vector2(0f, 3.5f), predictedColor, 1.5f);

        ArcadeDartsThrowView? last = view.LastDart;
        if (last is not null)
        {
            float clampRadius = (float)Math.Min(last.LandedRadius, 1.12) * radius;
            Vector2 landed = MatchDartsPolar(center, clampRadius, last.LandedAngleDegrees);
            DrawCircle(landed, 4f, ColYellow);
            DrawArc(landed, 6.5f, 0f, Mathf.Tau, 16, ColYellow, 1.5f);
        }

        // Правая колонка: счета, активный игрок, последний бросок.
        float x = 326f;
        float w = 282f;
        int localId = (_net ?? NetSession.Instance)?.LocalPlayerId ?? 0;
        DrawString(font, new Vector2(x, 150f), "СЧЁТ МАТЧА (3 РАУНДА × 3 ДРОТИКА)", HorizontalAlignment.Left, -1f, 8, ColDim);
        float y = 162f;
        for (int i = 0; i < view.Darts.Count && i < 4; i++)
        {
            ArcadeDartsSeatView seat = view.Darts[i];
            bool active = view.Phase == (int)ArcadeTablePhase.Playing && seat.PlayerId == view.ActivePlayerId;
            bool isLocal = seat.PlayerId == localId;
            var row = new Rect2(x - 4f, y, w + 4f, 30f);
            DrawRect(row, active ? ColHighlight : Alpha(ColChoiceBg, 0.7f));
            DrawRect(row, active ? ColYellow : (isLocal ? ColGreen : Alpha(ColDimBorder, 0.6f)), false, active || isLocal ? 1.2f : 1f);
            DrawString(font, new Vector2(x + 2f, y + 13f), FitSingleLine(font, NameOf(view, seat.PlayerId), 150f, 9), HorizontalAlignment.Left, -1f, 9, active ? ColYellow : ColText);
            DrawTextRight(font, x + w - 4f, y + 15f, Int(seat.TotalScore), 14, active ? ColYellow : ColGreen);
            DrawString(
                font,
                new Vector2(x + 2f, y + 25f),
                $"ход: {Int(seat.TurnScore)} · дротики: {Int(seat.DartsInTurn)}/{DartsRules.DartsPerTurn} · лучший: {Int(seat.BestTurnScore)}",
                HorizontalAlignment.Left,
                -1f,
                8,
                ColDim);
            y += 33f;
        }

        string lastLine = last is null
            ? "Последний бросок: —"
            : $"Бросок: {NameOf(view, last.PlayerId)} · {ShortSegmentOf(last)} = +{Int(last.Points)} (ход {Int(last.TurnScore)})";
        DrawString(font, new Vector2(x, y + 12f), FitSingleLine(font, lastLine, w, 9), HorizontalAlignment.Left, -1f, 9, ColYellow);

        string aimLine = $"Прицел: {Int((int)Math.Round(_dartsAimDegrees, MidpointRounding.AwayFromZero))}° · сектор {Int(DartsRules.SectorNumberAtAngle(_dartsAimDegrees))} · сила {Int((int)Math.Round(_dartsPower * 100.0, MidpointRounding.AwayFromZero))}%";
        DrawString(font, new Vector2(x, y + 28f), FitSingleLine(font, aimLine, w, 9), HorizontalAlignment.Left, -1f, 9, ColText);
        string expectLine = $"Ожидаемо: {ShortSegmentOf(predicted)} = {Int(predicted.Points)} очк. · X — выровнять по сектору";
        DrawString(font, new Vector2(x, y + 44f), FitSingleLine(font, expectLine, w, 9), HorizontalAlignment.Left, -1f, 9, ColCyan);

        if (view.ActivePlayerId > 0 && view.ActivePlayerId != localId)
        {
            string turnLine = "СЕЙЧАС ХОДИТ: " + NameOf(view, view.ActivePlayerId);
            DrawString(font, new Vector2(x, y + 64f), FitSingleLine(font, turnLine, w, 10), HorizontalAlignment.Left, -1f, 10, ColYellow);
        }
    }

    private void DrawDartWedge(Vector2 center, float innerRadius, float outerRadius, double startDeg, double endDeg, Color color)
    {
        const int segments = 3;
        double step = (endDeg - startDeg) / segments;
        for (int s = 0; s < segments; s++)
        {
            double a0 = startDeg + (step * s);
            double a1 = a0 + step;
            Vector2 inner0 = MatchDartsPolar(center, innerRadius, a0);
            Vector2 outer0 = MatchDartsPolar(center, outerRadius, a0);
            Vector2 outer1 = MatchDartsPolar(center, outerRadius, a1);
            Vector2 inner1 = MatchDartsPolar(center, innerRadius, a1);
            if (innerRadius <= 0.01f)
            {
                DrawColoredPolygon(new[] { center, outer0, outer1 }, color);
            }
            else
            {
                DrawColoredPolygon(new[] { inner0, outer0, outer1 }, color);
                DrawColoredPolygon(new[] { inner0, outer1, inner1 }, color);
            }
        }
    }

    private static Vector2 MatchDartsPolar(Vector2 center, double radius, double angleDegrees)
    {
        double radians = angleDegrees * (Math.PI / 180.0);
        return new Vector2(
            center.X + (float)(Math.Sin(radians) * radius),
            center.Y - (float)(Math.Cos(radians) * radius));
    }

    private static string ShortSegmentOf(DartSegment segment)
    {
        if (segment.Ring == DartRing.Miss)
        {
            return "МИМО";
        }

        if (segment.Ring == DartRing.OuterBull)
        {
            return "БУЛЛ 25";
        }

        if (segment.Ring == DartRing.InnerBull)
        {
            return "ЯБЛОЧКО 50";
        }

        string multiplier = segment.Ring switch
        {
            DartRing.Triple => "×3",
            DartRing.Double => "×2",
            _ => "×1",
        };
        return Int(segment.Sector) + multiplier;
    }

    private static string ShortSegmentOf(ArcadeDartsThrowView last)
    {
        if (last.Ring == (int)DartRing.Miss)
        {
            return "МИМО";
        }

        if (last.Ring == (int)DartRing.OuterBull)
        {
            return "БУЛЛ 25";
        }

        if (last.Ring == (int)DartRing.InnerBull)
        {
            return "ЯБЛОЧКО 50";
        }

        string multiplier = last.Ring switch
        {
            (int)DartRing.Triple => "×3",
            (int)DartRing.Double => "×2",
            _ => "×1",
        };
        return Int(last.Sector) + multiplier;
    }

    // ------------------------------------------------------------------ Очко 21

    private void DrawCardsGame(Font font, ArcadeTableView view)
    {
        int count = view.Cards.Count;
        if (count == 0)
        {
            DrawTextCentered(font, 320f, 250f, "Ожидание раздачи…", 10, ColDim);
            return;
        }

        int cols = count <= 1 ? 1 : 2;
        int rows = count <= 2 ? 1 : 2;
        float cellW = GameAreaW / cols;
        float cellH = GameAreaH / rows;
        int localId = (_net ?? NetSession.Instance)?.LocalPlayerId ?? 0;

        for (int i = 0; i < count; i++)
        {
            ArcadeCardsSeatView cards = view.Cards[i];
            int col = i % cols;
            int row = i / cols;
            float boxX = GameAreaX + (col * cellW);
            float boxY = GameAreaY + (row * cellH);
            bool isLocal = cards.PlayerId == localId;
            bool isActive = view.Phase == (int)ArcadeTablePhase.Playing && !view.BettingOpen && view.ActivePlayerId == cards.PlayerId;
            var box = new Rect2(boxX + 2f, boxY + 2f, cellW - 4f, cellH - 4f);
            DrawRect(box, isActive ? ColHighlight : Alpha(ColChoiceBg, 0.6f));
            DrawRect(box, isActive ? ColYellow : (isLocal ? ColGreen : Alpha(ColDimBorder, 0.7f)), false, isActive || isLocal ? 1.5f : 1f);

            float x = boxX + 7f;
            float y = boxY + 14f;
            string name = NameOf(view, cards.PlayerId);
            DrawString(
                font,
                new Vector2(x, y),
                FitSingleLine(font, $"{name} · {Int(cards.Chips)} фишек · ставка {Int(cards.Bet)}", cellW - 14f, 9),
                HorizontalAlignment.Left,
                -1f,
                9,
                isActive ? ColYellow : (isLocal ? ColGreen : ColText));

            string status = CardsStatusLabel(cards);
            if (status.Length > 0)
            {
                DrawTextRight(font, boxX + cellW - 8f, y, status, 8, CardsStatusColor(cards));
            }

            float dealerLabelY = y + 13f;
            string dealerSum = cards.DealerHoleHidden
                ? $"дилер: {Int(cards.DealerVisibleTotal)} + ?"
                : $"дилер: {Int(cards.DealerVisibleTotal)}";
            DrawString(font, new Vector2(x, dealerLabelY), dealerSum, HorizontalAlignment.Left, -1f, 8, ColDim);
            float dealerCardsX = x + 86f;
            float cardW = 22f;
            float cardH = 30f;
            for (int c = 0; c < cards.DealerCards.Count; c++)
            {
                DrawMiniCard(font, new Vector2(dealerCardsX + (c * (cardW + 3f)), dealerLabelY - 20f), cardW, cardH, cards.DealerCards[c], faceDown: false);
            }

            if (cards.DealerHoleHidden)
            {
                DrawMiniCard(font, new Vector2(dealerCardsX + (cards.DealerCards.Count * (cardW + 3f)), dealerLabelY - 20f), cardW, cardH, null, faceDown: true);
            }

            float playerLabelY = dealerLabelY + 34f;
            DrawString(font, new Vector2(x, playerLabelY), $"игрок: {Int(cards.PlayerTotal)}", HorizontalAlignment.Left, -1f, 8, ColCyan);
            float playerCardsX = x + 86f;
            for (int c = 0; c < cards.PlayerCards.Count && c < 8; c++)
            {
                DrawMiniCard(font, new Vector2(playerCardsX + (c * (cardW + 3f)), playerLabelY - 20f), cardW, cardH, cards.PlayerCards[c], faceDown: false);
            }

            if (cards.IsBankrupt)
            {
                DrawString(font, new Vector2(x, playerLabelY + 18f), "БАНКРОТ — наблюдает", HorizontalAlignment.Left, -1f, 8, ColRed);
            }
        }

    }

    private static string CardsStatusLabel(ArcadeCardsSeatView cards)
    {
        if (cards.IsBankrupt)
        {
            return "БАНКРОТ";
        }

        if (cards.Phase == (int)TwentyOnePhase.PlayerTurn)
        {
            return cards.PlayerTotal == TwentyOneRules.Blackjack && cards.PlayerCards.Count == 2 ? "БЛЕКДЖЕК!" : "ХОД ИГРОКА";
        }

        return (TwentyOneOutcome)cards.Outcome switch
        {
            TwentyOneOutcome.PlayerWin => "ПОБЕДА",
            TwentyOneOutcome.PlayerBlackjack => "БЛЕКДЖЕК ×1.5",
            TwentyOneOutcome.DealerBust => "ДИЛЕР ПЕРЕБРАЛ",
            TwentyOneOutcome.DealerWin => "ДИЛЕР СИЛЬНЕЕ",
            TwentyOneOutcome.PlayerBust => "ПЕРЕБОР",
            TwentyOneOutcome.Push => "НИЧЬЯ",
            _ => string.Empty,
        };
    }

    private static Color CardsStatusColor(ArcadeCardsSeatView cards)
    {
        if (cards.Phase == (int)TwentyOnePhase.PlayerTurn)
        {
            return ColCyan;
        }

        return (TwentyOneOutcome)cards.Outcome switch
        {
            TwentyOneOutcome.PlayerWin or TwentyOneOutcome.PlayerBlackjack or TwentyOneOutcome.DealerBust => ColGreen,
            TwentyOneOutcome.Push => ColYellow,
            _ => ColRed,
        };
    }

    private void DrawMiniCard(Font font, Vector2 pos, float width, float height, ArcadeCardView? card, bool faceDown)
    {
        var rect = new Rect2(pos.X, pos.Y, width, height);
        if (faceDown || card is null)
        {
            DrawRect(rect, new Color(0.04f, 0.16f, 0.20f));
            DrawRect(rect, Alpha(ColCyan, 0.8f), false, 1f);
            DrawTextCentered(font, pos.X + (width * 0.5f), pos.Y + (height * 0.62f), "?", 11, ColCyan);
            return;
        }

        Color bg = new(0.88f, 0.86f, 0.78f);
        DrawRect(rect, bg);
        DrawRect(rect, new Color(0.08f, 0.10f, 0.14f, 0.8f), false, 1f);
        bool red = card.Suit is (int)CardSuit.Hearts or (int)CardSuit.Diamonds;
        Color ink = red ? new Color(0.70f, 0.12f, 0.12f) : new Color(0.08f, 0.10f, 0.14f);
        string rank = TwentyOneRules.RankLabel(card.Rank);
        string suit = card.Suit switch
        {
            (int)CardSuit.Spades => "♠",
            (int)CardSuit.Hearts => "♥",
            (int)CardSuit.Diamonds => "♦",
            _ => "♣",
        };
        DrawTextCentered(font, pos.X + (width * 0.5f), pos.Y + 12f, rank, 9, ink);
        DrawTextCentered(font, pos.X + (width * 0.5f), pos.Y + 25f, suit, 10, ink);
    }

    // ------------------------------------------------------------------ Итоги и нижняя панель

    private void DrawFinishedOverlay(Font font, ArcadeTableView view, ArcadeGameKind kind)
    {
        DrawRect(new Rect2(GameAreaX, GameAreaY, GameAreaW, GameAreaH), new Color(0f, 0f, 0f, 0.74f));
        var box = new Rect2(160f, 156f, 320f, 190f);
        DrawRect(box, ColPanelBg);
        DrawRect(box, ColGreen, false, 2f);
        DrawRect(new Rect2(box.Position + new Vector2(3f, 3f), box.Size - new Vector2(6f, 6f)), Alpha(ColCyan, 0.4f), false, 1f);
        DrawTextCentered(font, 320f, 186f, "МАТЧ ЗАВЕРШЁН", 16, ColGreen);

        var winnerNames = new List<string>();
        for (int i = 0; i < view.WinnerPlayerIds.Count; i++)
        {
            winnerNames.Add(NameOf(view, view.WinnerPlayerIds[i]));
        }

        string winnerLine;
        Color winnerColor;
        if (winnerNames.Count == 0)
        {
            winnerLine = "НИЧЬЯ / НЕТ ПОБЕДИТЕЛЯ";
            winnerColor = ColYellow;
        }
        else if (winnerNames.Count == 1)
        {
            winnerLine = "ПОБЕДА: " + winnerNames[0];
            winnerColor = ColGreen;
        }
        else
        {
            winnerLine = "НИЧЬЯ: " + string.Join(", ", winnerNames);
            winnerColor = ColYellow;
        }

        DrawTextCentered(font, 320f, 212f, FitSingleLine(font, winnerLine, 296f, 11), 11, winnerColor);

        float y = 232f;
        bool useResult = _lastResult is not null && _lastResult.MatchIndex == view.MatchIndex
            && string.Equals(_lastResult.TableId, view.TableId, StringComparison.Ordinal);
        if (useResult)
        {
            for (int i = 0; i < _lastResult!.Scores.Count && i < 4; i++)
            {
                ArcadeResultScoreView score = _lastResult.Scores[i];
                DrawString(font, new Vector2(184f, y), FitSingleLine(font, score.Name, 170f, 9), HorizontalAlignment.Left, -1f, 9, ColText);
                DrawTextRight(font, 456f, y, Int(score.Score), 10, ColCyan);
                y += 16f;
            }
        }
        else
        {
            for (int i = 0; i < view.Seats.Count && i < 4; i++)
            {
                ArcadeSeatView seat = view.Seats[i];
                DrawString(font, new Vector2(184f, y), FitSingleLine(font, seat.Name, 170f, 9), HorizontalAlignment.Left, -1f, 9, ColText);
                DrawTextRight(font, 456f, y, Int(seat.Score), 10, ColCyan);
                y += 16f;
            }
        }

        int votes = 0;
        for (int i = 0; i < view.Seats.Count; i++)
        {
            if (view.Seats[i].RematchVote)
            {
                votes++;
            }
        }

        DrawTextCentered(
            font,
            320f,
            y + 12f,
            $"Реванш: {Int(votes)}/{Int(view.Seats.Count)} голосов · Enter/A — голосовать · Esc — выйти",
            8,
            ColYellow);
        DrawTextCentered(font, 320f, y + 26f, "Выход из-за стола не прерывает реванш остальных", 8, ColDim);
    }

    private void DrawTableActionBar(Font font, ArcadeTableView view, ArcadeGameKind kind)
    {
        int localId = (_net ?? NetSession.Instance)?.LocalPlayerId ?? 0;
        ArcadeSeatView? seat = FindSeat(view, localId);
        bool isObserver = seat is null;

        string hint;
        string primaryLabel = string.Empty;
        Action? primaryAction = null;
        switch ((ArcadeTablePhase)view.Phase)
        {
            case ArcadeTablePhase.Waiting:
                hint = isObserver
                    ? "Вы наблюдаете за столом · Esc — выйти"
                    : (_net?.IsHost ?? false)
                        ? "Хост: дождитесь готовности всех и нажмите «СТАРТ»"
                        : "Отметьте готовность — хост увидит и сможет начать матч";
                if (!isObserver)
                {
                    bool host = _net?.IsHost ?? false;
                    primaryLabel = host ? "СТАРТ" : (seat!.Ready ? "НЕ ГОТОВ" : "ГОТОВ");
                    primaryAction = () => HandleCommand(ArcadeCommand.Confirm);
                }

                break;

            case ArcadeTablePhase.Playing:
                if (isObserver)
                {
                    hint = "Вы наблюдаете за матчем · Esc — выйти";
                }
                else if (kind == ArcadeGameKind.Snake)
                {
                    hint = "Стрелки/WASD — поворот вашей змейки";
                }
                else if (kind == ArcadeGameKind.Darts)
                {
                    bool myTurn = view.ActivePlayerId == localId;
                    hint = myTurn ? "Ваш бросок: Enter/A — метнуть дротик" : "Ходит " + NameOf(view, view.ActivePlayerId);
                    primaryLabel = myTurn ? "БРОСОК" : "ЖДЁМ";
                    primaryAction = myTurn ? () => HandleCommand(ArcadeCommand.Confirm) : null;
                }
                else
                {
                    if (view.BettingOpen)
                    {
                        hint = "Окно ставок: ←→ — ставка, Enter — раздать";
                        primaryLabel = "РАЗДАТЬ";
                        primaryAction = () => HandleCommand(ArcadeCommand.Confirm);
                    }
                    else
                    {
                        bool myTurn = view.ActivePlayerId == localId;
                        hint = myTurn ? "Ваш ход: Enter — взять, X/S/↓ — хватит" : "Ходит " + NameOf(view, view.ActivePlayerId);
                        primaryLabel = myTurn ? "ВЗЯТЬ" : "ЖДЁМ";
                        primaryAction = myTurn ? () => HandleCommand(ArcadeCommand.Confirm) : null;
                    }
                }

                break;

            case ArcadeTablePhase.Finished:
                hint = isObserver ? "Вы наблюдаете · Esc — выйти" : "Голосуйте за реванш — матч начнётся, когда проголосуют все";
                if (!isObserver)
                {
                    primaryLabel = "РЕВАНШ";
                    primaryAction = () => HandleCommand(ArcadeCommand.Confirm);
                }

                break;

            default:
                hint = string.Empty;
                break;
        }

        DrawString(
            font,
            new Vector2(34f, 404f),
            FitSingleLine(font, hint, primaryAction is null && isObserver ? 460f : 360f, 8),
            HorizontalAlignment.Left,
            -1f,
            8,
            ColText);

        if (primaryAction is not null)
        {
            DrawActionButton(font, new Rect2(396f, 388f, 102f, 24f), primaryLabel, primaryAction, 9, ColGreen);
        }

        DrawActionButton(font, new Rect2(506f, 388f, 100f, 24f), "ВЫЙТИ", () => HandleCommand(ArcadeCommand.Pause), 9, isObserver ? ColCyan : ColYellow);
    }

    // ------------------------------------------------------------------ Общие хелперы отрисовки

    private int AddClickTarget(Rect2 rect, Action action, int menuIndex = -1)
    {
        int index = _clickTargets.Count;
        _clickTargets.Add(new ClickTarget(rect, action, menuIndex));
        return index;
    }

    private void DrawActionButton(Font font, Rect2 rect, string label, Action action, int fontSize, Color accent)
    {
        int index = AddClickTarget(rect, action);
        bool hover = index == _hoverIndex;
        DrawRect(rect, hover ? ColHighlight : ColContentBg);
        DrawRect(rect, hover ? accent : Alpha(accent, 0.55f), false, hover ? 1.5f : 1f);
        DrawTextCentered(
            font,
            rect.Position.X + (rect.Size.X * 0.5f),
            rect.Position.Y + (rect.Size.Y * 0.5f) + (fontSize * 0.36f),
            label,
            fontSize,
            hover ? accent : ColText);
    }

    private void DrawTextRight(Font font, float rightX, float baselineY, string text, int fontSize, Color color)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X;
        DrawString(font, new Vector2(rightX - width, baselineY), text, HorizontalAlignment.Left, -1f, fontSize, color);
    }

    private void DrawTextCentered(Font font, float centerX, float baselineY, string text, int fontSize, Color color)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X;
        DrawString(font, new Vector2(centerX - (width * 0.5f), baselineY), text, HorizontalAlignment.Left, -1f, fontSize, color);
    }

    private static Color Alpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    private static string Int(int value) => value.ToString("0", CultureInfo.InvariantCulture);

    private static string FitSingleLine(Font font, string text, float maxWidth, int fontSize)
    {
        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
        {
            return text;
        }

        string trimmed = text;
        while (trimmed.Length > 1 && font.GetStringSize(trimmed + "…", HorizontalAlignment.Left, -1f, fontSize).X > maxWidth)
        {
            trimmed = trimmed[..^1];
        }

        return trimmed + "…";
    }
}
