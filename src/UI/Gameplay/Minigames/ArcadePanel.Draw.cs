using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Minigames;
using Godot;

namespace DarkSpace.UI.Gameplay.Minigames;

public partial class ArcadePanel
{
    // Палитра совпадает с PS1-темой полётных/станционных панелей (RunUiFormat / StationHubUiTheme).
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
    private static readonly Color ColInkLight = new(0.90f, 0.88f, 0.80f);
    private static readonly Color ColInkDark = new(0.08f, 0.10f, 0.14f);

    private const float PanelX = 14f;
    private const float PanelY = 8f;
    private const float PanelW = 612f;
    private const float PanelH = 464f;
    private const float TabY = 48f;
    private const float TabH = 28f;
    private const float TabW = 192f;
    private const float TabGap = 6f;
    private const float TabStartX = 26f;
    private const float ContentX = 24f;
    private const float ContentY = 84f;
    private const float ContentW = 592f;
    private const float ContentH = 338f;
    private const float FooterDividerY = 427f;
    private const float FooterLine1Y = 442f;
    private const float FooterLine2Y = 458f;

    // Змейка.
    private const float SnakeCell = 18f;
    private const float SnakeBoardX = 36f;
    private const float SnakeBoardY = 110f;
    private const float SnakeSideX = 478f;
    private const float SnakeSideY = 108f;
    private const float SnakeSideW = 138f;
    private const float SnakeSideH = 292f;

    // Дартс.
    private static readonly Vector2 DartsCenter = new(194f, 262f);
    private const float DartsRadius = 122f;
    private const float DartsColX = 354f;
    private const float DartsColW = 254f;
    private const int DartsArcSegments = 3;
    private const int DartsNumberFontSize = 10;

    // Очко 21.
    private const float CardsHandX = 44f;
    private const float CardsHandRight = 404f;
    private const float CardsDealerY = 130f;
    private const float CardsPlayerY = 240f;
    private const float CardsCardW = 54f;
    private const float CardsCardH = 74f;
    private const float CardsSideX = 424f;
    private const float CardsSideY = 112f;
    private const float CardsSideW = 188f;
    private const float CardsSideH = 296f;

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
        DrawTabs(font);
        DrawContentFrame();
        switch ((ArcadeGameKind)_activeGame)
        {
            case ArcadeGameKind.Snake:
                DrawSnake(font);
                break;
            case ArcadeGameKind.Darts:
                DrawDarts(font);
                break;
            default:
                DrawCards(font);
                break;
        }

        DrawFooter(font);
        if (_pauseMenuOpen)
        {
            // В меню паузы кликабельны только его строки — цели под оверлеем сбрасываем.
            _clickTargets.Clear();
            DrawPauseMenu(font);
        }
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

        // Лёгкие «сканлайны» CRT — процедурные горизонтальные линии.
        for (float y = PanelY + 6f; y < PanelY + PanelH - 4f; y += 4f)
        {
            DrawLine(
                new Vector2(PanelX + 4f, y),
                new Vector2(PanelX + PanelW - 4f, y),
                new Color(0f, 0f, 0f, 0.10f),
                1f);
        }

        DrawString(font, new Vector2(28f, 31f), "АРКАДА «АРХИМАНДРИТ-16»", HorizontalAlignment.Left, -1f, 16, ColGreen);
        string seedLabel = "PS1-ТЕРМИНАЛ · СИД 0x" + (_session.RootSeed & 0xFFFFFFFFUL).ToString("X8", CultureInfo.InvariantCulture);
        DrawTextRight(font, 612f, 30f, seedLabel, 10, ColCyan);
        DrawHeaderMultiplayerButton(font);
        DrawLine(new Vector2(26f, 40f), new Vector2(614f, 40f), ColDimBorder, 1f);
    }

    private void DrawHeaderMultiplayerButton(Font font)
    {
        var rect = new Rect2(326f, 15f, 104f, 18f);
        int targetIndex = AddClickTarget(rect, ArcadeCommand.Multiplayer);
        bool hover = targetIndex == _hoverIndex;
        DrawRect(rect, hover ? ColHighlight : ColChoiceBg);
        DrawRect(rect, hover ? ColGreen : Alpha(ColCyan, 0.65f), false, 1f);
        DrawTextCentered(font, rect.Position.X + (rect.Size.X * 0.5f), rect.Position.Y + 13f, "СТОЛ [M]", 9, hover ? ColGreen : ColCyan);
    }

    private void DrawTabs(Font font)
    {
        string[] labels = { "1 · ЗМЕЙКА НА ARCHI-16", "2 · ДАРТС КОЛОБКА", "3 · ОЧКО 21" };
        ArcadeCommand[] commands = { ArcadeCommand.SelectGame1, ArcadeCommand.SelectGame2, ArcadeCommand.SelectGame3 };
        for (int i = 0; i < GameCount; i++)
        {
            var rect = new Rect2(TabStartX + (i * (TabW + TabGap)), TabY, TabW, TabH);
            int targetIndex = AddClickTarget(rect, commands[i]);
            bool active = i == _activeGame;
            bool hover = targetIndex == _hoverIndex;
            DrawRect(rect, active ? ColHighlight : ColChoiceBg);
            DrawRect(rect, active ? ColGreen : (hover ? ColCyan : Alpha(ColDimBorder, 0.8f)), false, active ? 1.5f : 1f);
            if (active)
            {
                DrawRect(new Rect2(rect.Position.X, rect.Position.Y + rect.Size.Y - 3f, rect.Size.X, 3f), ColGreen);
            }

            Color color = active ? ColGreen : (hover ? ColText : ColDim);
            DrawTextCentered(font, rect.Position.X + (rect.Size.X * 0.5f), rect.Position.Y + 19f, labels[i], 11, color);
        }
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
            FitSingleLine(font, line1, 584f, 10),
            HorizontalAlignment.Left,
            -1f,
            10,
            ColText);
        DrawString(
            font,
            new Vector2(28f, FooterLine2Y),
            FitSingleLine(font, line2, 584f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            ColDim);
    }

    private (string Line1, string Line2) FooterHints() => (ArcadeGameKind)_activeGame switch
    {
        ArcadeGameKind.Snake => (
            "↑↓←→/WASD — поворот · Space/Enter — пауза · R — заново · Tab — игра · M — сетевой стол · Esc — меню",
            "Геймпад: D-pad/стик — поворот · A — пауза/старт · Start/B — меню · LB/RB — игра · Back — стол · мышь: вкладки/кнопки"),
        ArcadeGameKind.Darts => (
            "←→/AD — сектор · ↑↓/WS — сила · Space/Enter — бросок · X — выровнять · R — заново · M — стол · Esc — меню",
            "Геймпад: D-pad/стик — прицел и сила · A — бросок · X — выровнять · Y — заново · Start/B — меню · Back — стол · LB/RB — игра"),
        _ => (
            "Space/Enter — взять · S/↓ — хватит · ←→/AD — ставка · R — сброс · M — сетевой стол · Esc — меню",
            "Геймпад: D-pad/стик ←→ — ставка · A — взять/далее · X/↓ — хватит · Y — сброс · Back — стол · Start/B — меню · LB/RB — игра"),
    };

    private void DrawPauseMenu(Font font)
    {
        DrawRect(new Rect2(PanelX, PanelY, PanelW, PanelH), new Color(0f, 0f, 0f, 0.74f));
        var box = new Rect2(148f, 128f, 344f, 228f);
        DrawRect(box, ColPanelBg);
        DrawRect(box, ColGreen, false, 2f);
        DrawRect(new Rect2(box.Position + new Vector2(3f, 3f), box.Size - new Vector2(6f, 6f)), Alpha(ColCyan, 0.4f), false, 1f);
        DrawTextCentered(font, 320f, 162f, "ПАУЗА", 18, ColGreen);
        DrawTextCentered(font, 320f, 182f, "ИГРА: " + GameTitle((ArcadeGameKind)_activeGame), 10, ColCyan);

        string[] labels =
        {
            "ПРОДОЛЖИТЬ  [Enter / A]",
            "СМЕНИТЬ ИГРУ  [Tab / RB]",
            "СЕТЕВОЙ СТОЛ  [M / Back]",
            "ЗАКРЫТЬ АВТОМАТ  [Esc / B]",
        };
        ArcadeCommand[] commands = { ArcadeCommand.Confirm, ArcadeCommand.TabNext, ArcadeCommand.Multiplayer, ArcadeCommand.Pause };
        for (int i = 0; i < 4; i++)
        {
            var row = new Rect2(164f, 218f + (i * 28f), 312f, 25f);
            int targetIndex = AddClickTarget(row, commands[i]);
            bool hover = targetIndex == _hoverIndex;
            DrawRect(row, hover ? ColHighlight : ColChoiceBg);
            DrawRect(row, hover ? ColGreen : Alpha(ColDimBorder, 0.8f), false, hover ? 1.5f : 1f);
            DrawString(
                font,
                new Vector2(176f, row.Position.Y + 17f),
                (hover ? "▸ " : "  ") + labels[i],
                HorizontalAlignment.Left,
                -1f,
                11,
                hover ? ColGreen : ColText);
        }

        DrawTextCentered(font, 320f, 340f, "Esc в игре — пауза · Esc в меню — выход", 9, ColDim);
    }

    // ------------------------------------------------------------------ Змейка

    private void DrawSnake(Font font)
    {
        SnakeGame game = _snake;
        float boardW = game.Width * SnakeCell;
        float boardH = game.Height * SnakeCell;
        var boardOuter = new Rect2(SnakeBoardX - 2f, SnakeBoardY - 2f, boardW + 4f, boardH + 4f);
        DrawRect(boardOuter, new Color(0.012f, 0.02f, 0.035f));
        DrawRect(boardOuter, Alpha(ColCyan, 0.55f), false, 1f);
        var board = new Rect2(SnakeBoardX, SnakeBoardY, boardW, boardH);
        DrawRect(board, new Color(0.02f, 0.035f, 0.045f));

        for (int x = 1; x < game.Width; x++)
        {
            float px = SnakeBoardX + (x * SnakeCell);
            DrawLine(new Vector2(px, SnakeBoardY), new Vector2(px, SnakeBoardY + boardH), new Color(0.06f, 0.11f, 0.12f, 0.8f), 1f);
        }

        for (int y = 1; y < game.Height; y++)
        {
            float py = SnakeBoardY + (y * SnakeCell);
            DrawLine(new Vector2(SnakeBoardX, py), new Vector2(SnakeBoardX + boardW, py), new Color(0.06f, 0.11f, 0.12f, 0.8f), 1f);
        }

        if (game.HasFood)
        {
            DrawApple(game.Food);
        }

        int count = game.Body.Count;
        for (int i = count - 1; i >= 0; i--)
        {
            GridPoint segment = game.Body[i];
            var cell = new Rect2(
                SnakeBoardX + (segment.X * SnakeCell) + 1.5f,
                SnakeBoardY + (segment.Y * SnakeCell) + 1.5f,
                SnakeCell - 3f,
                SnakeCell - 3f);
            Color color;
            if (i == 0)
            {
                color = ColGreen;
            }
            else
            {
                float t = count > 1 ? (float)i / (count - 1) : 0f;
                color = new Color(0.30f, 0.82f, 0.08f).Lerp(new Color(0.0f, 0.55f, 0.62f), t);
            }

            DrawRect(cell, color);
            DrawRect(
                new Rect2(cell.Position + new Vector2(3f, 3f), cell.Size - new Vector2(6f, 6f)),
                new Color(0f, 0f, 0f, 0.22f));
        }

        DrawSnakeEyes(game.Head, game.Direction);

        string title = "ЗМЕЙКА НА ARCHI-16";
        DrawString(font, new Vector2(36f, 101f), title, HorizontalAlignment.Left, -1f, 13, ColGreen);
        DrawTextRight(font, 468f, 101f, "ПОЛЕ 24×16 · ЯБЛОКО +10", 9, ColDim);

        DrawSnakeSidePanel(font, game);

        if (game.IsGameOver)
        {
            bool won = game.Won;
            Color accent = won ? ColGreen : ColRed;
            var plaque = new Rect2(SnakeBoardX + 66f, SnakeBoardY + 92f, 300f, 100f);
            DrawRect(plaque, ColPanelBg);
            DrawRect(plaque, accent, false, 2f);
            DrawTextCentered(font, plaque.Position.X + 150f, plaque.Position.Y + 27f, won ? "ПОЛЕ ОЧИЩЕНО!" : "ИГРА ОКОНЧЕНА", 16, accent);
            DrawTextCentered(
                font,
                plaque.Position.X + 150f,
                plaque.Position.Y + 49f,
                $"СЧЁТ {Int(_snake.Score)} · РЕКОРД СЕССИИ {Int(_session.SnakeBestScore)}",
                11,
                ColText);
            DrawTextCentered(font, plaque.Position.X + 150f, plaque.Position.Y + 68f, "Enter/Space/A — заново · R — новая партия", 9, ColDim);
            DrawTextCentered(font, plaque.Position.X + 150f, plaque.Position.Y + 85f, "Tab — другая игра · Esc — меню", 9, ColDim);
        }
        else if (game.Status == SnakeStatus.Paused && !_pauseMenuOpen)
        {
            var plaque = new Rect2(SnakeBoardX + 96f, SnakeBoardY + 110f, 240f, 68f);
            DrawRect(plaque, ColPanelBg);
            DrawRect(plaque, ColYellow, false, 2f);
            DrawTextCentered(font, plaque.Position.X + 120f, plaque.Position.Y + 27f, "ПАУЗА", 16, ColYellow);
            DrawTextCentered(font, plaque.Position.X + 120f, plaque.Position.Y + 49f, "Space / Enter / A — продолжить", 9, ColText);
        }
    }

    private void DrawSnakeSidePanel(Font font, SnakeGame game)
    {
        var panel = new Rect2(SnakeSideX, SnakeSideY, SnakeSideW, SnakeSideH);
        DrawRect(panel, ColChoiceBg);
        DrawRect(panel, Alpha(ColDimBorder, 0.8f), false, 1f);
        float x = SnakeSideX + 8f;
        float right = SnakeSideX + SnakeSideW - 8f;

        DrawString(font, new Vector2(x, 124f), "СЧЁТ", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 154f), Int(game.Score), HorizontalAlignment.Left, -1f, 28, ColGreen);
        DrawString(font, new Vector2(x, 173f), "РЕКОРД СЕССИИ", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 191f), Int(_session.SnakeBestScore), HorizontalAlignment.Left, -1f, 15, ColYellow);
        DrawLine(new Vector2(x, 199f), new Vector2(right, 199f), ColDimBorder, 1f);

        DrawStatRow(font, x, right, 216f, "ДЛИНА", Int(game.Length), ColText);
        DrawStatRow(font, x, right, 233f, "ШАГ", Int(game.TickIntervalMs) + " мс", ColCyan);
        DrawStatRow(font, x, right, 250f, "СЪЕДЕНО", Int(game.FoodEaten), ColText);

        string statusText;
        Color statusColor;
        if (game.IsGameOver)
        {
            statusText = game.Won ? "ПОЛЕ ОЧИЩЕНО" : "ИГРА ОКОНЧЕНА";
            statusColor = game.Won ? ColGreen : ColRed;
        }
        else if (game.Status == SnakeStatus.Paused)
        {
            statusText = "ПАУЗА";
            statusColor = ColYellow;
        }
        else
        {
            statusText = "ИДЁТ ИГРА";
            statusColor = ColGreen;
        }

        var statusBox = new Rect2(x, 264f, SnakeSideW - 16f, 22f);
        DrawRect(statusBox, ColContentBg);
        DrawRect(statusBox, Alpha(statusColor, 0.7f), false, 1f);
        DrawTextCentered(font, statusBox.Position.X + (statusBox.Size.X * 0.5f), 279f, statusText, 9, statusColor);

        string confirmLabel = game.IsGameOver ? "ЗАНОВО (Enter / R)" : (game.Status == SnakeStatus.Paused ? "ПРОДОЛЖИТЬ (Space)" : "ПАУЗА (Space)");
        DrawActionButton(font, new Rect2(x, 294f, SnakeSideW - 16f, 23f), confirmLabel, ArcadeCommand.Confirm, 9, ColGreen);
        if (!game.IsGameOver)
        {
            DrawActionButton(font, new Rect2(x, 322f, SnakeSideW - 16f, 23f), "ЗАНОВО (R)", ArcadeCommand.Restart, 9, ColCyan);
        }

        DrawRect(new Rect2(x, 363f, 8f, 8f), ColGreen);
        DrawString(font, new Vector2(x + 13f, 371f), "ЗМЕЙКА", HorizontalAlignment.Left, -1f, 8, ColDim);
        DrawRect(new Rect2(x, 378f, 8f, 8f), ColRed);
        DrawString(font, new Vector2(x + 13f, 386f), "ЯБЛОКО +10", HorizontalAlignment.Left, -1f, 8, ColDim);
    }

    private void DrawApple(GridPoint food)
    {
        float cx = SnakeBoardX + ((food.X + 0.5f) * SnakeCell);
        float cy = SnakeBoardY + ((food.Y + 0.5f) * SnakeCell);
        DrawRect(new Rect2(cx - 6f, cy - 5f, 12f, 11f), ColRed);
        DrawRect(new Rect2(cx - 4f, cy - 7f, 8f, 14f), ColRed);
        DrawRect(new Rect2(cx - 4f, cy - 4f, 3f, 3f), new Color(1f, 0.72f, 0.62f));
        DrawRect(new Rect2(cx - 1f, cy - 9f, 2f, 3f), new Color(0.45f, 0.3f, 0.12f));
        DrawRect(new Rect2(cx + 1f, cy - 9f, 4f, 2f), ColGreen);
    }

    private void DrawSnakeEyes(GridPoint head, SnakeDirection direction)
    {
        float cx = SnakeBoardX + ((head.X + 0.5f) * SnakeCell);
        float cy = SnakeBoardY + ((head.Y + 0.5f) * SnakeCell);
        Vector2 forward = direction switch
        {
            SnakeDirection.Up => new Vector2(0f, -4f),
            SnakeDirection.Right => new Vector2(4f, 0f),
            SnakeDirection.Down => new Vector2(0f, 4f),
            _ => new Vector2(-4f, 0f),
        };
        Vector2 side = direction is SnakeDirection.Up or SnakeDirection.Down ? new Vector2(4f, 0f) : new Vector2(0f, 4f);
        DrawCircle(new Vector2(cx, cy) + forward + side, 2.2f, new Color(0.02f, 0.05f, 0.05f));
        DrawCircle(new Vector2(cx, cy) + forward - side, 2.2f, new Color(0.02f, 0.05f, 0.05f));
    }

    // ------------------------------------------------------------------ Дартс

    private void DrawDarts(Font font)
    {
        DrawString(font, new Vector2(36f, 101f), "ДАРТС КОЛОБКА", HorizontalAlignment.Left, -1f, 13, ColGreen);

        Vector2 center = DartsCenter;
        float radius = DartsRadius;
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

        // Спицы-разделители секторов.
        for (int i = 0; i < DartsRules.SectorCount; i++)
        {
            double boundaryDeg = (i * DartsRules.SectorArcDegrees) - (DartsRules.SectorArcDegrees * 0.5);
            Vector2 outer = DartsPolar(center, radius, boundaryDeg);
            Vector2 inner = DartsPolar(center, radius * DartsRules.OuterBullRadius, boundaryDeg);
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
            Vector2 pos = DartsPolar(center, radius + 15f, angle);
            string label = DartsRules.Sectors[i].ToString(CultureInfo.InvariantCulture);
            Color color = i == aimSectorIndex ? ColYellow : ColText;
            DrawTextCentered(font, pos.X, pos.Y + 3.5f, label, DartsNumberFontSize, color);
        }

        DartSegment predicted = DartsRules.Resolve(_dartsAimDegrees, DartsRules.RadiusForPower(_dartsPower));
        double predictedRadius = DartsRules.RadiusForPower(_dartsPower);
        float aimLineRadius = (float)Math.Min(Math.Max(predictedRadius, 0.12), 1.0) * radius;
        Vector2 aimPoint = DartsPolar(center, aimLineRadius, _dartsAimDegrees);
        DrawLine(center, aimPoint, Alpha(ColCyan, 0.85f), 2f);
        Vector2 predictedPoint = DartsPolar(center, (float)Math.Min(predictedRadius, 1.12) * radius, _dartsAimDegrees);
        Color predictedColor = predicted.Ring == DartRing.Miss ? ColRed : ColCyan;
        DrawArc(predictedPoint, 7f, 0f, Mathf.Tau, 20, predictedColor, 2f);
        DrawLine(predictedPoint + new Vector2(-4f, 0f), predictedPoint + new Vector2(4f, 0f), predictedColor, 1.5f);
        DrawLine(predictedPoint + new Vector2(0f, -4f), predictedPoint + new Vector2(0f, 4f), predictedColor, 1.5f);

        if (_hasLastLanding)
        {
            float clampRadius = (float)Math.Min(_lastLandedRadius, 1.12) * radius;
            Vector2 landed = DartsPolar(center, clampRadius, _lastLandedAngle);
            DrawCircle(landed, 4f, ColYellow);
            DrawArc(landed, 6.5f, 0f, Mathf.Tau, 16, ColYellow, 1.5f);
        }

        DrawDartsSide(font, predicted, predictedRadius);
    }

    private void DrawDartsSide(Font font, DartSegment predicted, double predictedRadius)
    {
        float x = DartsColX;
        float w = DartsColW;
        DrawRect(new Rect2(x - 8f, 92f, w + 4f, 318f), ColChoiceBg);
        DrawRect(new Rect2(x - 8f, 92f, w + 4f, 318f), Alpha(ColDimBorder, 0.8f), false, 1f);

        string turnLine = _darts.TurnComplete
            ? $"ХОД {Int(_darts.TurnNumber)} · ЗАВЕРШЁН"
            : $"ХОД {Int(_darts.TurnNumber)} · БРОШЕНО {Int(_darts.DartsThrownInTurn)}/{Int(_darts.DartsPerTurn)}";
        DrawString(font, new Vector2(x, 108f), turnLine, HorizontalAlignment.Left, -1f, 10, ColCyan);

        DrawString(font, new Vector2(x, 126f), "СУММА ХОДА", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 158f), Int(_darts.CurrentTurnScore), HorizontalAlignment.Left, -1f, 28, ColGreen);
        DrawString(font, new Vector2(x + 88f, 143f), "НОРМА: " + Int(_darts.TurnTarget), HorizontalAlignment.Left, -1f, 11, ColYellow);
        (string outcomeText, Color outcomeColor) = _darts.CurrentOutcome switch
        {
            DartsTurnOutcome.AboveTarget => ("ВЫШЕ НОРМЫ!", ColGreen),
            DartsTurnOutcome.OnTarget => ("ТОЧНО В НОРМУ!", ColGreen),
            DartsTurnOutcome.BelowTarget => ("НИЖЕ НОРМЫ", ColDim),
            _ => ("ИДЁТ ХОД", ColText),
        };
        DrawString(font, new Vector2(x + 88f, 159f), outcomeText, HorizontalAlignment.Left, -1f, 9, outcomeColor);

        DrawString(font, new Vector2(x, 177f), "ЛУЧШИЙ ХОД СЕССИИ", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 195f), Int(_session.DartsBestTurn), HorizontalAlignment.Left, -1f, 14, ColYellow);
        DrawLine(new Vector2(x, 202f), new Vector2(x + w, 202f), ColDimBorder, 1f);

        string aimLine = $"ПРИЦЕЛ: {Int((int)Math.Round(_dartsAimDegrees, MidpointRounding.AwayFromZero))}° · СЕКТОР {Int(DartsRules.SectorNumberAtAngle(_dartsAimDegrees))}";
        DrawString(font, new Vector2(x, 218f), FitSingleLine(font, aimLine, w, 11), HorizontalAlignment.Left, -1f, 11, ColText);
        string powerLine = $"СИЛА: {Int((int)Math.Round(_dartsPower * 100.0, MidpointRounding.AwayFromZero))}% · {RingName(predicted.Ring)}";
        DrawString(font, new Vector2(x, 234f), FitSingleLine(font, powerLine, w, 11), HorizontalAlignment.Left, -1f, 11, ColText);
        string expectLine = $"ОЖИДАЕМО: {ShortSegment(predicted)} = {Int(predicted.Points)} очк.";
        DrawString(font, new Vector2(x, 250f), FitSingleLine(font, expectLine, w, 12), HorizontalAlignment.Left, -1f, 12, ColCyan);

        // Шкала силы с отметками зон.
        var bar = new Rect2(x, 260f, w, 14f);
        DrawRect(bar, new Color(0.015f, 0.025f, 0.04f));
        float fill = (float)Math.Clamp(_dartsPower, 0.0, 1.0) * w;
        if (fill > 0f)
        {
            Color fillColor = predicted.Ring switch
            {
                DartRing.Triple => ColGreen,
                DartRing.Double => ColYellow,
                DartRing.InnerBull or DartRing.OuterBull => ColRed,
                DartRing.Miss => ColRed,
                _ => ColCyan,
            };
            DrawRect(new Rect2(x, 260f, fill, 14f), Alpha(fillColor, 0.78f));
        }

        float[] markers =
        {
            (float)(DartsRules.TripleInnerRadius / DartsRules.MaxPowerRadius),
            (float)(DartsRules.TripleOuterRadius / DartsRules.MaxPowerRadius),
            (float)(DartsRules.DoubleInnerRadius / DartsRules.MaxPowerRadius),
            (float)(DartsRules.DoubleOuterRadius / DartsRules.MaxPowerRadius),
        };
        foreach (float marker in markers)
        {
            float mx = x + (marker * w);
            DrawLine(new Vector2(mx, 260f), new Vector2(mx, 274f), Alpha(ColText, 0.75f), 1f);
        }

        DrawRect(bar, Alpha(ColDimBorder, 0.95f), false, 1f);
        DrawString(font, new Vector2(x, 287f), "0 БУЛЛ", HorizontalAlignment.Left, -1f, 8, ColDim);
        DrawTextCentered(font, x + (w * 0.5f), 287f, "50 ТРОЙНОЕ", 8, ColDim);
        DrawTextRight(font, x + w, 287f, "80 ДВОЙНОЕ", 8, ColDim);

        DrawString(font, new Vector2(x, 303f), "ДРОТИКИ ХОДА", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 318f), TurnDartsSummary(), HorizontalAlignment.Left, -1f, 11, ColText);

        string lastLine = _lastThrow is null
            ? "БРОСОК: —"
            : $"БРОСОК: {ShortSegment(_lastThrow.Segment)} = {Int(_lastThrow.Points)} очк.";
        DrawString(font, new Vector2(x, 336f), FitSingleLine(font, lastLine, w, 11), HorizontalAlignment.Left, -1f, 11, ColYellow);

        string throwLabel = _darts.TurnComplete ? "СЛЕД. ХОД (Space)" : "БРОСОК (Space)";
        DrawActionButton(font, new Rect2(x, 350f, 164f, 24f), throwLabel, ArcadeCommand.Confirm, 10, ColGreen);
        DrawActionButton(font, new Rect2(x + 170f, 350f, 84f, 24f), "ЗАНОВО (R)", ArcadeCommand.Restart, 9, ColCyan);
        DrawString(font, new Vector2(x, 392f), "X — выровнять прицел по центру сектора", HorizontalAlignment.Left, -1f, 9, ColDim);
    }

    private string TurnDartsSummary()
    {
        int total = _darts.DartsPerTurn;
        var parts = new List<string>(total);
        for (int i = 0; i < total; i++)
        {
            parts.Add(i < _dartsTurnDarts.Count ? ShortSegment(_dartsTurnDarts[i]) : "—");
        }

        return string.Join(" · ", parts);
    }

    private void DrawDartWedge(Vector2 center, float innerRadius, float outerRadius, double startDeg, double endDeg, Color color)
    {
        double step = (endDeg - startDeg) / DartsArcSegments;
        for (int s = 0; s < DartsArcSegments; s++)
        {
            double a0 = startDeg + (step * s);
            double a1 = a0 + step;
            Vector2 inner0 = DartsPolar(center, innerRadius, a0);
            Vector2 outer0 = DartsPolar(center, outerRadius, a0);
            Vector2 outer1 = DartsPolar(center, outerRadius, a1);
            Vector2 inner1 = DartsPolar(center, innerRadius, a1);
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

    private static Vector2 DartsPolar(Vector2 center, double radius, double angleDegrees)
    {
        double radians = angleDegrees * (Math.PI / 180.0);
        return new Vector2(
            center.X + (float)(Math.Sin(radians) * radius),
            center.Y - (float)(Math.Cos(radians) * radius));
    }

    private static string RingName(DartRing ring) => ring switch
    {
        DartRing.Miss => "МИМО",
        DartRing.Single => "ОДИНАРНОЕ ×1",
        DartRing.Double => "УДВОЕНИЕ ×2",
        DartRing.Triple => "УТРОЕНИЕ ×3",
        DartRing.OuterBull => "БУЛЛ 25",
        DartRing.InnerBull => "ЯБЛОЧКО 50",
        _ => "—",
    };

    private static string ShortSegment(DartSegment segment)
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

    // ------------------------------------------------------------------ Очко 21

    private void DrawCards(Font font)
    {
        TwentyOneGame game = _cards;
        DrawString(font, new Vector2(36f, 101f), "ОЧКО 21 · ПРОТИВ АРХИТЕКТОРА-16", HorizontalAlignment.Left, -1f, 13, ColGreen);
        int displayRound = Math.Max(1, game.RoundsPlayed + (game.Phase == TwentyOnePhase.PlayerTurn ? 1 : 0));
        string statLine = $"РАЗДАЧА {Int(displayRound)} · W/L/P {Int(game.Wins)}/{Int(game.Losses)}/{Int(game.Pushes)}";
        DrawTextRight(font, 612f, 101f, statLine, 10, ColCyan);

        bool dealerBust = game.Phase == TwentyOnePhase.RoundOver && game.DealerTotal > TwentyOneRules.Blackjack;
        string dealerSum = game.DealerHoleHidden
            ? $"СУММА {Int(game.DealerVisibleTotal)} + ?"
            : $"СУММА {Int(game.DealerTotal)}";
        DrawString(
            font,
            new Vector2(CardsHandX, 123f),
            "ДИЛЕР · " + dealerSum,
            HorizontalAlignment.Left,
            -1f,
            11,
            dealerBust ? ColRed : ColCyan);
        DrawHand(font, game.DealerCards, CardsHandX, CardsDealerY, game.DealerHoleHidden);

        DrawLine(new Vector2(36f, 214f), new Vector2(404f, 214f), ColDimBorder, 1f);

        int playerTotal = game.PlayerTotal;
        Color playerColor = playerTotal > TwentyOneRules.Blackjack ? ColRed : (playerTotal == TwentyOneRules.Blackjack ? ColGreen : ColText);
        string playerSum = $"ИГРОК · СУММА {Int(playerTotal)}" + (playerTotal > TwentyOneRules.Blackjack ? " · ПЕРЕБОР" : string.Empty);
        DrawString(font, new Vector2(CardsHandX, 232f), playerSum, HorizontalAlignment.Left, -1f, 11, playerColor);
        DrawHand(font, game.PlayerCards, CardsHandX, CardsPlayerY, hideSecond: false);

        DrawCardsStatusBox(font, game);
        DrawCardsSide(font, game);
    }

    private void DrawHand(Font font, IReadOnlyList<PlayingCard> cards, float startX, float y, bool hideSecond)
    {
        int count = cards.Count;
        if (count == 0)
        {
            return;
        }

        float available = CardsHandRight - startX;
        float step = count <= 5 ? CardsCardW + 6f : (available - CardsCardW) / (count - 1);
        for (int i = 0; i < count; i++)
        {
            var rect = new Rect2(startX + (i * step), y, CardsCardW, CardsCardH);
            bool faceDown = hideSecond && i == 1;
            DrawPlayingCard(font, rect, cards[i], faceDown);
        }
    }

    private void DrawPlayingCard(Font font, Rect2 rect, PlayingCard card, bool faceDown)
    {
        if (faceDown)
        {
            DrawRect(rect, new Color(0.05f, 0.10f, 0.15f));
            DrawRect(rect, ColCyan, false, 1.5f);
            var inner = new Rect2(rect.Position + new Vector2(4f, 4f), rect.Size - new Vector2(8f, 8f));
            DrawRect(inner, Alpha(ColCyan, 0.38f), false, 1f);
            Vector2 p0 = rect.Position;
            Vector2 s = rect.Size;
            DrawLine(p0 + new Vector2(8f, 8f), p0 + new Vector2(s.X - 8f, s.Y - 8f), Alpha(ColCyan, 0.25f), 1f);
            DrawLine(p0 + new Vector2(8f, s.Y - 8f), p0 + new Vector2(s.X - 8f, 8f), Alpha(ColCyan, 0.25f), 1f);
            DrawTextCentered(font, p0.X + (s.X * 0.5f), p0.Y + (s.Y * 0.5f) + 6f, "?", 18, ColCyan);
            return;
        }

        bool red = card.Suit is CardSuit.Hearts or CardSuit.Diamonds;
        Color ink = red ? ColRed : ColInkDark;
        DrawRect(rect, ColInkLight);
        DrawRect(rect, new Color(0.45f, 0.45f, 0.40f), false, 1f);
        DrawString(font, rect.Position + new Vector2(5f, 18f), TwentyOneRules.RankLabel(card.Rank), HorizontalAlignment.Left, -1f, 15, ink);
        DrawString(font, rect.Position + new Vector2(6f, 32f), SuitGlyph(card.Suit), HorizontalAlignment.Left, -1f, 11, ink);
        DrawTextCentered(font, rect.Position.X + (rect.Size.X * 0.58f), rect.Position.Y + (rect.Size.Y * 0.68f), SuitGlyph(card.Suit), 22, ink);
    }

    private static string SuitGlyph(CardSuit suit) => suit switch
    {
        CardSuit.Spades => "♠",
        CardSuit.Hearts => "♥",
        CardSuit.Diamonds => "♦",
        CardSuit.Clubs => "♣",
        _ => "?",
    };

    private void DrawCardsStatusBox(Font font, TwentyOneGame game)
    {
        var box = new Rect2(36f, 322f, 368f, 46f);
        if (game.Phase == TwentyOnePhase.PlayerTurn)
        {
            DrawRect(box, ColChoiceBg);
            DrawRect(box, Alpha(ColGreen, 0.7f), false, 1f);
            DrawString(font, new Vector2(46f, 341f), "ВАШ ХОД · ВЗЯТЬ КАРТУ ИЛИ ОСТАНОВИТЬСЯ", HorizontalAlignment.Left, -1f, 11, ColGreen);
            DrawString(font, new Vector2(46f, 358f), "Space/Enter/A — взять · S/↓/X — хватит · ←/→ — ставка после раунда", HorizontalAlignment.Left, -1f, 9, ColDim);
            return;
        }

        (string title, Color color) = game.Outcome switch
        {
            TwentyOneOutcome.PlayerBlackjack => ("БЛЕКДЖЕК! ВЫПЛАТА 3:2", ColYellow),
            TwentyOneOutcome.PlayerWin => ("ПОБЕДА!", ColGreen),
            TwentyOneOutcome.DealerBust => ("ДИЛЕР ПЕРЕБРАЛ — ПОБЕДА!", ColGreen),
            TwentyOneOutcome.DealerWin => ("ДИЛЕР СИЛЬНЕЕ", ColRed),
            TwentyOneOutcome.PlayerBust => ("ПЕРЕБОР!", ColRed),
            TwentyOneOutcome.Push => ("НИЧЬЯ — СТАВКА ВОЗВРАЩЕНА", ColCyan),
            _ => ("РАУНД ЗАВЕРШЁН", ColText),
        };
        DrawRect(box, ColChoiceBg);
        DrawRect(box, Alpha(color, 0.75f), false, 1f);
        DrawString(font, new Vector2(46f, 341f), title, HorizontalAlignment.Left, -1f, 12, color);
        int net = TwentyOneRules.SettlementPayout(game.Outcome, game.Bet) - game.Bet;
        string netText = net > 0 ? "+" + Int(net) : Int(net);
        string lower = game.IsBankrupt
            ? $"ИТОГ {netText} · ФИШКИ КОНЧИЛИСЬ — R — СБРОС СЕССИИ"
            : $"ИТОГ {netText} · {Int(game.PlayerTotal)} : {Int(game.DealerTotal)} · Space/Enter/A — новая раздача";
        DrawString(
            font,
            new Vector2(46f, 358f),
            FitSingleLine(font, lower, 348f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            game.IsBankrupt ? ColYellow : ColDim);
    }

    private void DrawCardsSide(Font font, TwentyOneGame game)
    {
        var panel = new Rect2(CardsSideX, CardsSideY, CardsSideW, CardsSideH);
        DrawRect(panel, ColChoiceBg);
        DrawRect(panel, Alpha(ColDimBorder, 0.8f), false, 1f);
        float x = CardsSideX + 10f;
        float w = CardsSideW - 20f;

        DrawString(font, new Vector2(x, 128f), "ФИШКИ АРКАДЫ", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 158f), Int(game.Chips), HorizontalAlignment.Left, -1f, 26, ColYellow);
        DrawTextRight(font, x + w, 158f, "БАНК", 9, ColDim);

        DrawString(font, new Vector2(x, 180f), "СТАВКА", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 200f), Int(game.Bet), HorizontalAlignment.Left, -1f, 16, ColGreen);
        DrawTextRight(font, x + w, 200f, game.Phase == TwentyOnePhase.RoundOver ? "←/→ изменить" : "в игре", 9, ColDim);

        DrawString(font, new Vector2(x, 222f), "ЛУЧШИЙ БАНК СЕССИИ", HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawString(font, new Vector2(x, 240f), Int(Math.Max(_session.CardsBestChips, game.BestChips)), HorizontalAlignment.Left, -1f, 13, ColText);
        DrawLine(new Vector2(x, 248f), new Vector2(x + w, 248f), ColDimBorder, 1f);

        string phaseText = game.Phase == TwentyOnePhase.PlayerTurn
            ? "ХОД ИГРОКА"
            : (game.IsBankrupt ? "БАНКРОТ" : "РАУНД ЗАВЕРШЁН");
        Color phaseColor = game.Phase == TwentyOnePhase.PlayerTurn ? ColGreen : (game.IsBankrupt ? ColRed : ColCyan);
        DrawString(font, new Vector2(x, 266f), phaseText, HorizontalAlignment.Left, -1f, 10, phaseColor);
        DrawString(font, new Vector2(x, 281f), "Блекджек ×1.5 · дилер стоит на 17", HorizontalAlignment.Left, -1f, 8, ColDim);

        if (game.Phase == TwentyOnePhase.PlayerTurn)
        {
            DrawActionButton(font, new Rect2(x, 292f, w, 24f), "ВЗЯТЬ (Space)", ArcadeCommand.Confirm, 11, ColGreen);
            DrawActionButton(font, new Rect2(x, 322f, w, 24f), "ХВАТИТ (S / X)", ArcadeCommand.Secondary, 11, ColYellow);
            DrawActionButton(font, new Rect2(x, 354f, w, 22f), "СБРОС СЕССИИ (R)", ArcadeCommand.Restart, 9, ColDim);
        }
        else if (game.CanNextRound)
        {
            DrawActionButton(font, new Rect2(x, 292f, w, 24f), "НОВАЯ РАЗДАЧА (Enter)", ArcadeCommand.Confirm, 10, ColGreen);
            DrawTextCentered(font, x + (w * 0.5f), 338f, "A/D или ←/→ — ставка", 10, ColDim);
            DrawActionButton(font, new Rect2(x, 354f, w, 22f), "СБРОС СЕССИИ (R)", ArcadeCommand.Restart, 9, ColDim);
        }
        else
        {
            DrawActionButton(font, new Rect2(x, 292f, w, 24f), "СБРОС СЕССИИ (R)", ArcadeCommand.Restart, 10, ColRed);
            DrawTextCentered(font, x + (w * 0.5f), 338f, "R — новая сессия (100 фишек)", 9, ColYellow);
        }

        DrawTextCentered(font, x + (w * 0.5f), 394f, "Только внутри Аркады", 8, ColDim);
    }

    // ------------------------------------------------------------------ Общие хелперы отрисовки

    private int AddClickTarget(Rect2 rect, ArcadeCommand command)
    {
        int index = _clickTargets.Count;
        _clickTargets.Add(new ClickTarget(rect, command));
        return index;
    }

    private void DrawActionButton(Font font, Rect2 rect, string label, ArcadeCommand command, int fontSize, Color accent)
    {
        int index = AddClickTarget(rect, command);
        bool hover = index == _hoverIndex;
        DrawRect(rect, hover ? ColHighlight : ColContentBg);
        DrawRect(rect, hover ? accent : Alpha(accent, 0.55f), false, hover ? 1.5f : 1f);
        DrawTextCentered(font, rect.Position.X + (rect.Size.X * 0.5f), rect.Position.Y + (rect.Size.Y * 0.5f) + (fontSize * 0.36f), label, fontSize, hover ? accent : ColText);
    }

    private void DrawStatRow(Font font, float x, float right, float baselineY, string label, string value, Color valueColor)
    {
        DrawString(font, new Vector2(x, baselineY), label, HorizontalAlignment.Left, -1f, 9, ColDim);
        DrawTextRight(font, right, baselineY, value, 10, valueColor);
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

    private static string GameTitle(ArcadeGameKind kind) => kind switch
    {
        ArcadeGameKind.Snake => "ЗМЕЙКА НА ARCHI-16",
        ArcadeGameKind.Darts => "ДАРТС КОЛОБКА",
        _ => "ОЧКО 21",
    };
}
